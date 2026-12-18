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

    [SerializeField] private ProjectStartup projectStartup;

    private SampleManager sampleManager;

    private ListView sampleList;
    private Label selectedSampleLabel;
    private Label statusLabel;

    private PianoRoll pianoRoll;

    private List<SampleData> samples = new List<SampleData>();

    private readonly List<PlacedNote> notes = new List<PlacedNote>();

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

        importButton.clicked += ImportSample;

        Button refreshButton = root.Q<Button>("RefreshButton");

        refreshButton.clicked += RefreshSamplesFromFolder;

        if (previewAudioSource == null)
        {
            previewAudioSource = gameObject.AddComponent<AudioSource>();
        }

        projectStartup.ProjectCreated += OnProjectCreated;

        previewAudioSource.playOnAwake = false;
        previewAudioSource.spatialBlend = 0f;
        previewAudioSource.loop = false;
        previewAudioSource.dopplerLevel = 0f;

        SetupSampleList();

        pianoRoll = new PianoRoll(
            Bars,
            Rows,
            LowestMidi
        );

        rollSheet.Clear();
        rollSheet.Add(pianoRoll);

        pianoRoll.CellClicked += OnPianoCellClicked;

        BuildPianoKeys(keysHost);
    }

    private void OnDestroy()
    {
        projectStartup.ProjectCreated -= OnProjectCreated;

        if (previewAudioSource != null)
        {
            previewAudioSource.Stop();
            previewAudioSource.clip = null;
        }

        foreach (SampleData sample in samples)
        {
            if (sample != null && sample.Clip != null)
            {
                Destroy(sample.Clip);
                sample.Clip = null;
            }
        }
    }

    private void OnProjectCreated(ProjectManager manager)
    {
        sampleManager = new SampleManager(manager);

        samples = sampleManager.Samples;

        sampleList.itemsSource = samples;

        RefreshSampleList();

        // checken of er handmatig samples zijn toegevoegd aan het mapje want sommige mensen vinden dat chill om te doen ipv de import knop vinden
        if (!sampleManager.ScanSamplesFolder(
            out List<SampleData> addedSamples,
            out string error))
        {
            SetStatus(error);
            return;
        }

        foreach (SampleData sample in samples)
        {
            StartCoroutine(LoadSampleClip(sample));
        }

        RefreshSampleList();
    }

    private IEnumerator LoadSampleClip(SampleData sample)
    {
        string error = null;

        yield return sampleManager.LoadSample(
            sample,
            message => error = message
        );

        if (error != null)
        {
            Debug.LogError(
                "Could not load sample: " +
                sample.Name + " - " + error
            );

            SetStatus("Could not load sample: " + sample.Name);
            yield break;
        }

        RefreshSampleList();
    }

    private void SetupSampleList()
    {
        sampleList.itemsSource = samples;

        // knop maken als er iets word toegevoegd
        sampleList.makeItem = () =>
        {
            Button sampleButton = new Button();

            sampleButton.AddToClassList("Button");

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

        // info doorgeven zodat als je op het knopje klikt de sample daadwerkelijk word geselecteerd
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

    //bestand import functionalitijd met behulp van, en voorbeelden van de plugin, van StandaloneFileBrowser van github
    private void ImportSample()
    {
        var filters = new[] {new ExtensionFilter("WAV Audio", "wav")};

        string[] paths = StandaloneFileBrowser.OpenFilePanel(
            "Import WAV Samples",
            "",
            filters,
            true
        );

        if (paths == null || paths.Length == 0)
            return;

        bool success = sampleManager.ImportSamples(
            paths,
            out List<SampleData> imported,
            out int skipped,
            out string error
        );

        if (!success)
        {
            SetStatus(error);
            return;
        }

        foreach (SampleData sample in imported)
        {
            StartCoroutine(LoadSampleClip(sample));
        }

        RefreshSampleList();

        SetStatus(
            $"Imported: {imported.Count} | Skipped: {skipped}"
        );

        if (!string.IsNullOrEmpty(error))
        {
            Debug.LogWarning(error);
        }
    }

    private void SelectSample(SampleData sample)
    {
        selectedSample = sample;
        selectedSampleLabel.text = "Selected: " + sample.Name;

        //zodat de piano roll weet welke sample geselect is, en de visuals van de roll kan updaten
        pianoRoll.SetSelectedSample(sample.Id);

        RefreshSampleList();
    }

    private void RefreshSampleList()
    {
        sampleList.RefreshItems();
    }

    private void PlaySample(SampleData sample, int midiNote)
    {
        previewAudioSource.Stop();

        // verschil toepassen van de pitch vergeleken met de root midi note van de sample
        int semitones = midiNote - sample.RootMidiNote;

        float pitchFactor = Mathf.Pow(
            2f,
            semitones / 12f
        );

        previewAudioSource.clip = sample.Clip;
        previewAudioSource.pitch = pitchFactor;

        previewAudioSource.Play();
    }

    private void RefreshSamplesFromFolder()
    {
        if (!sampleManager.ScanSamplesFolder(
            out List<SampleData> addedSamples,
            out string error))
        {
            SetStatus(error);
            return;
        }

        foreach (SampleData sample in addedSamples)
        {
            StartCoroutine(LoadSampleClip(sample));
        }

        RefreshSampleList();

        SetStatus(
            $"Found {addedSamples.Count} new samples."
        );
    }

    private void OnPianoCellClicked(int step, int midiNote)
    {
        if (selectedSample == null)
        {
            SetStatus("No sample selected.");
            return;
        }

        // als de noot exact hetzelde is kan deze worden verwijderd, anders mag de andere noot eroverheen en gebeurd er niks
        int existingIndex = notes.FindIndex(n =>
            n.Step == step &&
            n.MidiPitch == midiNote &&
            n.SampleId == selectedSample.Id
        );
        if (existingIndex >= 0)
        {
            notes.RemoveAt(existingIndex);

            pianoRoll.SetNotes(notes);

            SetStatus("Deleted note.");
            return;
        }

        //verder gaan met plaatsen van nieuwe noot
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