using System;
using System.IO;
using System.Globalization;
using UnityEngine;

public class ProjectManager
{
    public const int CurrentFormatVersion = 1;

    public const string ProjectFileName = "project.json";
    public const string SongFileName = "song.json";
    public const string SamplesFolderName = "Samples";

    public ProjectData CurrentProject { get; private set; }

    public string CurrentProjectDirectory { get; private set; }

    public bool CreateProject(
        string parentDirectory,
        string projectName,
        out string errorMessage)
    {
        errorMessage = null;

        // of gekozen locatie bestaat
        if (string.IsNullOrWhiteSpace(parentDirectory) || !Directory.Exists(parentDirectory))
        {
            errorMessage = "Invalid project location.";
            return false;
        }

        projectName = projectName?.Trim();

        if (!IsValidProjectName(projectName))
        {
            errorMessage = "Invalid project name.";
            return false;
        }

        string projectDirectory = Path.Combine(parentDirectory, projectName);

        // ff checken of er al een project met deze naam bestaat
        if (Directory.Exists(projectDirectory) || File.Exists(projectDirectory))
        {
            errorMessage = "A project with this name already exists.";
            return false;
        }

        bool directoryCreated = false;

        try
        {
            // Hoofdmap aanmaken
            Directory.CreateDirectory(projectDirectory);
            directoryCreated = true;

            // Samples map aanmaken
            string samplesDirectory = Path.Combine(projectDirectory, SamplesFolderName);
            Directory.CreateDirectory(samplesDirectory);

            // Projectgegevens schrijven
            ProjectData projectData = new ProjectData
            {
                projectName = projectName,

                createdOn = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),

                songFile = SongFileName,

                samplesFolder = SamplesFolderName
            };

            string projectJson = JsonUtility.ToJson(projectData, true);
            string projectFilePath = Path.Combine(projectDirectory, ProjectFileName);

            File.WriteAllText(projectFilePath, projectJson);

            // Voorlopig leeg song.json aanmaken
            string songFilePath = Path.Combine(projectDirectory, SongFileName);

            // Project actief maken
            CurrentProject = projectData;

            CurrentProjectDirectory = projectDirectory;

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);

            // partialy made projectfile cleanupppp
            if (directoryCreated)
            {
                try
                {
                    Directory.Delete(projectDirectory, true);
                }
                catch (Exception cleanupException)
                {
                    Debug.LogWarning(
                        "Could not clean up incomplete project: " +
                        cleanupException.Message
                    );
                }
            }

            errorMessage = "Could not create project: " +
                           exception.Message;

            return false;
        }
    }

    // of je niks goofy hebt getyped als een incapabele gebruiker
    private bool IsValidProjectName(string projectName)
    {
        if (string.IsNullOrWhiteSpace(projectName))
            return false;

        if (projectName == "." || projectName == "..")
            return false;

        if (projectName.IndexOfAny(
            Path.GetInvalidFileNameChars()) >= 0)
        {
            return false;
        }

        if (projectName.EndsWith(" ") ||
            projectName.EndsWith("."))
        {
            return false;
        }

        return true;
    }

    public bool SaveProjectMetadata(out string errorMessage)
    {
        errorMessage = null;

        if (CurrentProject == null || string.IsNullOrEmpty(CurrentProjectDirectory))
        {
            errorMessage = "No active project.";
            return false;
        }

        try
        {
            string json = JsonUtility.ToJson(CurrentProject, true);

            string filePath = Path.Combine(CurrentProjectDirectory, ProjectFileName);

            File.WriteAllText(filePath, json);

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);

            errorMessage = exception.Message;

            return false;
        }
    }
}
