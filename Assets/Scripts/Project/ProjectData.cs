using System;
using System.Collections.Generic;

[Serializable]
public class ProjectData
{
    public string projectName;

    public string createdOn;

    public string songFile;

    public string samplesFolder;

    public List<SampleData> samples = new List<SampleData>();
}
