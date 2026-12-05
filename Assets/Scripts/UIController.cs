using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Networking;

using SFB;

public class UIController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private UIDocument uiDocument;
    [SerializeField] private AudioSource previewAudioSource;

    private ListView sampleList;
    private Label selectedSampleLabel;
    private Label statusLabel;

    private PianoRoll pianoRoll;

    // Alle geïmporteerde samples.
    private readonly List<SampleData> samples = new List<SampleData>();

    // Alle geplaatste noten.
    private readonly List<PlacedNote> notes = new List<PlacedNote>();

    // De momenteel geselecteerde sample.
    private SampleData selectedSample;

    private const int Bars = 4;
    private const int Rows = 24;
    private const int LowestMidi = 48;

    private void Start()
    {
        VisualElement root = uiDocument.rootVisualElement;

        Button importButton = root.Q<Button>("ImportButton");

        sampleList = root.Q<ListView>("SampleList");

        selectedSampleLabel = root.Q<Label>("SelectedLabel");

        statusLabel = root.Q<Label>("StatusLabel");

        VisualElement rollSheet = root.Q<VisualElement>("PianoSheet");

        VisualElement keysHost = root.Q<VisualElement>("PianoKeys");

        //om de knop te koppelen
        importButton.clicked += ImportSample;

        // AudioSource aanmaken
        if (previewAudioSource == null)
        {
            previewAudioSource = gameObject.AddComponent<AudioSource>();
        }

        previewAudioSource.playOnAwake = false;
        previewAudioSource.spatialBlend = 0f;
        previewAudioSource.loop = false;
        previewAudioSource.dopplerLevel = 0f;

        SetupSampleList();

        // Pianoroll aanmaken
        pianoRoll = new PianoRoll(
            Bars,
            Rows,
            LowestMidi
        );

        rollSheet.Clear();
        rollSheet.Add(pianoRoll);

        pianoRoll.CellClicked += OnPianoCellClicked;

        // Piano-toetsen links vullen
        if (keysHost != null) BuildPianoKeys(keysHost);
    }

    private void SetupSampleList()
    {
        if (sampleList == null)
        {
            Debug.LogError("SampleList ListView not found!");
            return;
        }

        sampleList.itemsSource = samples;

        // knoppie maken als er iets word toegevoegd
        sampleList.makeItem = () =>
        {
            Button sampleButton = new Button();

            sampleButton.AddToClassList("SampleButton");

            sampleButton.clicked += () =>
            {
                SampleData sample = sampleButton.userData as SampleData;

                if (sample != null)
                {
                    SelectSample(sample);
                }
            };

            return sampleButton;
        };

        // info doorgeven zodat als je op het knoppie klikt de sample daadwerkelijk word geselecteerd
        sampleList.bindItem = (element, index) =>
        {
            Button sampleButton = (Button)element;

            SampleData sample = samples[index];

            sampleButton.text = sample.Name;

            sampleButton.userData = sample;

            
            sampleButton.EnableInClassList("is-selected", sample == selectedSample);
        };

        sampleList.selectionType = SelectionType.None;

        sampleList.RefreshItems();
    }

    //bestand import functionalitijd met behulp van en voorbeelden van de plugin van StandaloneFileBrowser van github

    private void ImportSample()
    {
        var filters = new[]
        {
            new ExtensionFilter("WAV Audio", "wav")
        };

        string[] paths =
            StandaloneFileBrowser.OpenFilePanel(
                "Import WAV Sample",
                "",
                filters,
                false
            );

        if (paths == null || paths.Length == 0)
            return;

        string path = paths[0];

        if (!File.Exists(path))
        {
            SetStatus("File doesn't exist");
            return;
        }

        StartCoroutine(LoadSample(path));
    }

    private IEnumerator LoadSample(string path)
    {
        SetStatus("Loading...");

        string fileUri;

        try
        {
            fileUri = new Uri(path).AbsoluteUri;
        }
        catch (UriFormatException)
        {
            SetStatus("Invalid route");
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
                Debug.LogError(request.error);
                SetStatus("Coudnt load sample");
                yield break;
            }

            AudioClip clip =
                DownloadHandlerAudioClip.GetContent(request);

            if (clip == null)
            {
                SetStatus("No valid audio found");
                yield break;
            }

            SampleData sample = new SampleData
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = Path.GetFileNameWithoutExtension(path),
                FilePath = path,
                Clip = clip,
                RootMidiNote = 60
            };

            samples.Add(sample);

            SelectSample(sample);

            SetStatus("Sample imported: " + sample.Name);
        }
    }

    // sample selecteren en de UI bijwerken om de geselecteerde sample weer te geven.

    private void SelectSample(SampleData sample)
    {
        selectedSample = sample;

        if (selectedSampleLabel != null)
        {
            selectedSampleLabel.text =
                "Selected: " + sample.Name;
        }

        RefreshSampleList();
    }

    private void RefreshSampleList()
    {
        sampleList.RefreshItems();
    }

    private void PlaySample(SampleData sample, int midiNote)
    {
        if (sample == null || sample.Clip == null)
            return;

        previewAudioSource.Stop();

        // Verschil tussen de originele toonhoogte
        // en de toonhoogte van de aangeklikte rij.
        int semitones = midiNote - sample.RootMidiNote;

        float pitchFactor = Mathf.Pow(
            2f,
            semitones / 12f
        );

        previewAudioSource.clip = sample.Clip;
        previewAudioSource.pitch = pitchFactor;

        previewAudioSource.Play();
    }

    private void OnPianoCellClicked(int step, int midiNote)
    {
        if (selectedSample == null)
        {
            SetStatus("Bro you dont have a sample");
            return;
        }

        // controleren of er al een noot op deze plek staat
        int existingIndex = notes.FindIndex(n => n.Step == step && n.MidiPitch == midiNote);

        // opniew klikken verwijdert de bestaande noot
        if (existingIndex >= 0)
        {
            notes.RemoveAt(existingIndex);
            pianoRoll.SetNotes(notes);

            SetStatus("Deleted note");
            return;
        }

        PlacedNote newNote = new PlacedNote
        {
            Step = step,
            MidiPitch = midiNote,
            LengthSteps = 1,
            SampleId = selectedSample.Id
        };

        notes.Add(newNote);

        pianoRoll.SetNotes(notes);

        PlaySample(selectedSample, midiNote);

        SetStatus("Note placed at step " + (step + 1));
    }

    // de visuals voor de piano keys

    private void BuildPianoKeys(VisualElement keysHost)
    {
        keysHost.Clear();

        for (
            int midi = LowestMidi + Rows - 1;
            midi >= LowestMidi;
            midi--
        )
        {
            Label keyLabel = new Label(MidiName(midi));

            keyLabel.AddToClassList("piano-key-label");

            keysHost.Add(keyLabel);
        }
    }

    private string MidiName(int midi)
    {
        string[] noteNames =
        {
            "C", "C#", "D", "D#", "E", "F",
            "F#", "G", "G#", "A", "A#", "B"
        };

        int octave = (midi / 12) - 1;

        return noteNames[midi % 12] + octave;
    }

    private void SetStatus(string message)
    {
        if (statusLabel != null)
            statusLabel.text = message;
    }
}