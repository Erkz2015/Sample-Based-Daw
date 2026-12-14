using System;
using UnityEngine;
using UnityEngine.UIElements;
using SFB;

public class ProjectStartup : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private UIDocument uiDocument;

    private readonly ProjectManager projectManager = new ProjectManager();

    private VisualElement startWindow;
    private VisualElement newWindow;
    private VisualElement editWindow;

    private Button newProjectButton;
    private Button createProjectButton;
    private Button cancelProjectButton;

    private TextField projectNameField;

    private Label projectLocationLabel;
    private Label projectStatusLabel;

    private string selectedParentDirectory;

    // gegevens beschikbaar maken voor ander script
    public ProjectData CurrentProject => projectManager.CurrentProject;

    public string CurrentProjectDirectory => projectManager.CurrentProjectDirectory;


    private void Start()
    {
        if (uiDocument == null)
        {
            Debug.LogError("UIDocument is missing!");
            return;
        }

        VisualElement root = uiDocument.rootVisualElement;

        startWindow = root.Q<VisualElement>("StartWindow");
        newWindow = root.Q<VisualElement>("NewWindow");
        editWindow = root.Q<VisualElement>("EditWindow");

        newProjectButton = root.Q<Button>("NewProjectButton");
        createProjectButton = root.Q<Button>("CreateProjectButton");
        cancelProjectButton = root.Q<Button>("CancelProjectButton");

        projectNameField = root.Q<TextField>("ProjectNameField");

        projectLocationLabel = root.Q<Label>("ProjectLocationLabel");
        projectStatusLabel = root.Q<Label>("CreateProjectStatusLabel");

        if (startWindow == null ||
            newWindow == null ||
            editWindow == null ||
            newProjectButton == null ||
            createProjectButton == null ||
            cancelProjectButton == null ||
            projectNameField == null)
        {
            Debug.LogError(
                "Required project UI elements are missing!"
            );

            return;
        }

        editWindow.SetEnabled(false);

        newWindow.style.display = DisplayStyle.None;

        newProjectButton.clicked += OnNewProjectClicked;
        createProjectButton.clicked += CreateProject;
        cancelProjectButton.clicked += CancelCreateProject;
    }

    private void OnDestroy()
    {
        if (newProjectButton != null)
            newProjectButton.clicked -= OnNewProjectClicked;

        if (createProjectButton != null)
            createProjectButton.clicked -= CreateProject;

        if (cancelProjectButton != null)
            cancelProjectButton.clicked -= CancelCreateProject;
    }

    private void OnNewProjectClicked()
    {
        StandaloneFileBrowser.OpenFolderPanelAsync(
            "Choose Project Location",
            "",
            false,
            OnParentFolderSelected
        );
    }


    // Locatie ontvangen van de file browser als je op de new project knop hebt gedrukt
    private void OnParentFolderSelected(string[] paths)
    {
        if (paths == null || paths.Length == 0)
            return;

        selectedParentDirectory = paths[0];

        projectNameField.value = "New Project";

        if (projectLocationLabel != null)
        {
            projectLocationLabel.text = selectedParentDirectory;
        }

        SetStatus("");

        startWindow.SetEnabled(false);

        newWindow.style.display = DisplayStyle.Flex;

        projectNameField.Focus();
    }

    private void CreateProject()
    {
        if (string.IsNullOrEmpty(selectedParentDirectory))
            return;

        string projectName = projectNameField.value;

        string errorMessage;

        bool success = projectManager.CreateProject(
            selectedParentDirectory,
            projectName,
            out errorMessage
        );

        if (!success)
        {
            SetStatus(errorMessage);
            return;
        }

        Debug.Log( "Project created: " + projectManager.CurrentProjectDirectory);

        EnterEditor();
    }

    private void CancelCreateProject()
    {
        newWindow.style.display = DisplayStyle.None;

        startWindow.SetEnabled(true);

        selectedParentDirectory = null;

        SetStatus("");
    }

    private void EnterEditor()
    {
        newWindow.style.display = DisplayStyle.None;

        startWindow.style.display = DisplayStyle.None;

        editWindow.style.display = DisplayStyle.Flex;

        editWindow.SetEnabled(true);
    }


    private void SetStatus(string message)
    {
        if (projectStatusLabel != null)
        {
            projectStatusLabel.text = message;
        }
    }
}
