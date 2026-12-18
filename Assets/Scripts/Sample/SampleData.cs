using System;
using UnityEngine;

[Serializable]
public class SampleData
{
    public string Id;
    public string Name;

    public string RelativePath;

    public int RootMidiNote = 60;

    // word niet geschreven naar de json file
    [NonSerialized]
    public AudioClip Clip;
}