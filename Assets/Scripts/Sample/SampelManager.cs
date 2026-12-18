using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

public class SampleManager
{
    private readonly ProjectManager projectManager;

    public List<SampleData> Samples
    {
        get
        {
            if (projectManager.CurrentProject == null)
                return null;

            if (projectManager.CurrentProject.samples == null)
            {
                projectManager.CurrentProject.samples =
                    new List<SampleData>();
            }

            return projectManager.CurrentProject.samples;
        }
    }

    public SampleManager(ProjectManager projectManager)
    {
        this.projectManager = projectManager;

        if (projectManager.CurrentProject != null &&
            projectManager.CurrentProject.samples == null)
        {
            projectManager.CurrentProject.samples = new List<SampleData>();
        }
    }

    public bool ImportSamples(
        string[] sourcePaths,
        out List<SampleData> importedSamples,
        out int skippedCount,
        out string errorMessage)
    {
        importedSamples = new List<SampleData>();
        skippedCount = 0;
        errorMessage = null;

        if (!TryGetSamplesDirectory(out string samplesDirectory))
        {
            errorMessage = "No active project.";
            return false;
        }

        Directory.CreateDirectory(samplesDirectory);

        List<string> importErrors = new List<string>();

        foreach (string sourcePath in sourcePaths)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) ||
                !File.Exists(sourcePath))
            {
                skippedCount++;
                continue;
            }

            // Alleen WAV mogelijk als samplebestand
            if (!string.Equals(
                Path.GetExtension(sourcePath),
                ".wav",
                StringComparison.OrdinalIgnoreCase))
            {
                skippedCount++;
                continue;
            }

            string fileName = Path.GetFileName(sourcePath);

            string destinationPath = Path.Combine(
                samplesDirectory,
                fileName
            );

            string relativePath = (
                "Samples/" + fileName
            );

            // zorgt ervoor dat er geen duplicates komen bij de samples
            if (FileNameExists(samplesDirectory, fileName) ||
                IsRegistered(relativePath))
            {
                skippedCount++;
                continue;
            }

            try
            {
                File.Copy(
                    sourcePath,
                    destinationPath,
                    false
                );

                SampleData sample = CreateSample(
                    fileName,
                    relativePath
                );

                Samples.Add(sample);
                importedSamples.Add(sample);
            }
            catch (Exception exception)
            {
                skippedCount++;

                importErrors.Add(
                    fileName + ": " + exception.Message
                );
            }
        }
        if (importedSamples.Count > 0)
        {
            if (!projectManager.SaveProjectMetadata(
                out errorMessage))
            {
                return false;
            }
        }

        if (importErrors.Count > 0)
        {
            errorMessage = string.Join(
                "\n",
                importErrors
            );
        }

        return true;
    }

    public bool ScanSamplesFolder(
        out List<SampleData> addedSamples,
        out string errorMessage)
    {
        addedSamples = new List<SampleData>();
        errorMessage = null;

        //kleine check of het foldertje niet is verplaats of perongeluk verwijderd
        if (!TryGetSamplesDirectory(out string samplesDirectory))
        {
            errorMessage = "No active project.";
            return false;
        }

        try
        {
            Directory.CreateDirectory(samplesDirectory);

            string[] files = Directory.GetFiles(
                samplesDirectory,
                "*",
                SearchOption.TopDirectoryOnly
            );

            Array.Sort(
                files,
                StringComparer.OrdinalIgnoreCase
            );

            foreach (string file in files)
            {
                if (!string.Equals(
                    Path.GetExtension(file),
                    ".wav",
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string fileName = Path.GetFileName(file);
                string relativePath = "Samples/" + fileName;

                if (IsRegistered(relativePath))
                    continue;

                SampleData sample = CreateSample(
                    fileName,
                    relativePath
                );

                Samples.Add(sample);
                addedSamples.Add(sample);
            }

            if (addedSamples.Count > 0)
            {
                return projectManager.SaveProjectMetadata(
                    out errorMessage
                );
            }

            return true;
        }
        catch (Exception exception)
        {
            errorMessage = exception.Message;
            Debug.LogException(exception);

            return false;
        }
    }

    public IEnumerator LoadSample(
        SampleData sample,
        Action<string> onCompleted)
    {
        if (sample == null)
        {
            onCompleted?.Invoke("Invalid sample.");
            yield break;
        }

        if (!TryGetSamplePath(sample, out string filePath))
        {
            onCompleted?.Invoke("Invalid sample path.");
            yield break;
        }

        if (!File.Exists(filePath))
        {
            onCompleted?.Invoke(
                "Sample file not found: " + sample.Name
            );

            yield break;
        }

        string fileUri;

        try
        {
            fileUri = new Uri(filePath).AbsoluteUri;
        }
        catch (Exception exception)
        {
            onCompleted?.Invoke(exception.Message);
            yield break;
        }

        using (UnityWebRequest request =
            UnityWebRequestMultimedia.GetAudioClip(
                fileUri,
                AudioType.WAV
            ))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                onCompleted?.Invoke(request.error);
                yield break;
            }

            AudioClip clip =
                DownloadHandlerAudioClip.GetContent(request);

            if (clip == null)
            {
                onCompleted?.Invoke("Invalid audio file.");
                yield break;
            }

            clip.name = sample.Name;

            //oude clip opruimen als er een nieuwe geladen word
            if (sample.Clip != null)
            {
                UnityEngine.Object.Destroy(sample.Clip);
            }

            sample.Clip = clip;
        }

        onCompleted?.Invoke(null);
    }

    public bool RemoveSample(
        string sampleId,
        out string errorMessage)
    {
        errorMessage = null;

        SampleData sample = GetSampleById(sampleId);

        if (sample == null)
        {
            errorMessage = "Sample not found.";
            return false;
        }

        if (!TryGetSamplePath(sample, out string filePath))
        {
            errorMessage = "Invalid sample path.";
            return false;
        }

        int index = Samples.IndexOf(sample);

        //verwijdere uit de metadata, als backup kan hij teruggezet worden en dat zou goed moeten gaan aangezien insert ook check of het al bestaat
        Samples.RemoveAt(index);

        if (!projectManager.SaveProjectMetadata(
            out errorMessage))
        {
            Samples.Insert(index, sample);
            return false;
        }
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (Exception exception)
        {
            Samples.Insert(index, sample);

            projectManager.SaveProjectMetadata(out _);

            errorMessage = exception.Message;
            return false;
        }

        //runtime stoppen
        if (sample.Clip != null)
        {
            UnityEngine.Object.Destroy(sample.Clip);
            sample.Clip = null;
        }

        return true;
    }

    public SampleData GetSampleById(string id)
    {
        return Samples.Find(sample => sample.Id == id);
    }

    private SampleData CreateSample(
        string fileName,
        string relativePath)
    {
        return new SampleData
        {
            Id = Guid.NewGuid().ToString("N"),

            Name = Path.GetFileNameWithoutExtension(
                fileName
            ),

            RelativePath = relativePath,

            RootMidiNote = 60,

            Clip = null
        };
    }

    private bool IsRegistered(string relativePath)
    {
        string fileName = Path.GetFileName(relativePath);

        return Samples.Exists(sample =>
            string.Equals(
                Path.GetFileName(sample.RelativePath),
                fileName,
                StringComparison.OrdinalIgnoreCase
            )
        );
    }

    private bool FileNameExists(
        string directory,
        string fileName)
    {
        foreach (string file in Directory.GetFiles(directory))
        {
            if (string.Equals(
                Path.GetFileName(file),
                fileName,
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetSamplesDirectory(
        out string directory)
    {
        directory = null;

        if (string.IsNullOrWhiteSpace(
            projectManager.CurrentProjectDirectory))
        {
            return false;
        }

        directory = Path.Combine(
            projectManager.CurrentProjectDirectory,
            "Samples"
        );

        return true;
    }

    //kijke of het samplepad klopt, beetje opschonen en daarna het pad mee terug geven
    private bool TryGetSamplePath(
        SampleData sample,
        out string fullPath)
    {
        fullPath = null;

        if (sample == null ||
            string.IsNullOrWhiteSpace(sample.RelativePath))
        {
            return false;
        }

        try
        {
            string root = Path.GetFullPath(
                projectManager.CurrentProjectDirectory
            );

            if (Path.IsPathRooted(sample.RelativePath))
                return false;

            string relativePath = sample.RelativePath.Replace(
                '/',
                Path.DirectorySeparatorChar
            );

            string candidate = Path.GetFullPath(
                Path.Combine(root, relativePath)
            );

            string rootPrefix = root.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar
            ) + Path.DirectorySeparatorChar;

            if (!candidate.StartsWith(
                rootPrefix,
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            fullPath = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
