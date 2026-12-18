using System;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.UIElements;

public class PianoRoll : VisualElement
{
    private readonly int bars;
    private readonly int rowCount;
    private readonly int lowestMidi;

    private string selectedSampleId;

    private IReadOnlyList<PlacedNote> notes = new List<PlacedNote>();

    public event Action<int, int> CellClicked;

    private int TotalSteps => bars * 16;

    public PianoRoll(
        int bars,
        int rowCount,
        int lowestMidi
    )
    {
        this.bars = bars;
        this.rowCount = rowCount;
        this.lowestMidi = lowestMidi;

        style.flexGrow = 1;
        style.minHeight = 320;

        generateVisualContent += DrawContent;

        RegisterCallback<PointerDownEvent>(OnPointerDown);
    }

    public void SetNotes(IReadOnlyList<PlacedNote> currentNotes)
    {
        notes = currentNotes ?? new List<PlacedNote>();

        MarkDirtyRepaint();
    }

    public void SetSelectedSample(string sampleId)
    {
        selectedSampleId = sampleId;

        MarkDirtyRepaint();
    }

    private void DrawContent(MeshGenerationContext context)
    {
        Rect rect = contentRect;

        if (rect.width <= 0 || rect.height <= 0)
            return;

        Painter2D painter = context.painter2D;

        float cellWidth = rect.width / TotalSteps;
        float rowHeight = rect.height / rowCount;

        // achtergrond tekenen

        for (int row = 0; row < rowCount; row++)
        {
            int midi = lowestMidi + (rowCount - 1 - row);

            int pitchClass = midi % 12;

            bool isBlackKey =
                pitchClass == 1 ||
                pitchClass == 3 ||
                pitchClass == 6 ||
                pitchClass == 8 ||
                pitchClass == 10;

            Color rowColor = isBlackKey
                ? new Color(0.13f, 0.15f, 0.19f)
                : new Color(0.17f, 0.19f, 0.23f);

            Rect rowRect = new Rect(
                rect.xMin,
                rect.yMin + row * rowHeight,
                rect.width,
                rowHeight
            );

            FillRect(painter, rowRect, rowColor);
        }

        // bestaande noten tekenen
        Color inactiveNoteColor = new Color(
            0.14f, 0.32f, 0.50f
        );

        Color activeNoteColor = new Color(
            0.34f, 0.74f, 0.92f
        );


        // inactieve noten tekenen

        foreach (PlacedNote note in notes)
        {
            if (note.SampleId == selectedSampleId)
                continue;

            DrawNote(
                painter,
                note,
                cellWidth,
                rowHeight,
                inactiveNoteColor,
                false
            );
        }


        // actieve noten tekenen

        foreach (PlacedNote note in notes)
        {
            if (note.SampleId != selectedSampleId)
                continue;

            // Controleren of er een andere sample op exact dezelfde positie staat
            bool hasOtherSample = false;

            foreach (PlacedNote other in notes)
            {
                if (other.Step == note.Step &&
                    other.MidiPitch == note.MidiPitch &&
                    other.SampleId != selectedSampleId)
                {
                    hasOtherSample = true;
                    break;
                }
            }

            DrawNote(
                painter,
                note,
                cellWidth,
                rowHeight,
                activeNoteColor,
                hasOtherSample
            );
        }

        // verticaal is timing

        for (int step = 0; step <= TotalSteps; step++)
        {
            bool isBar = step % 16 == 0;
            bool isBeat = step % 4 == 0;

            float x =
                rect.xMin + step * cellWidth;

            Color lineColor = isBar
                ? new Color(0.65f, 0.70f, 0.78f)
                : new Color(0.32f, 0.36f, 0.43f);

            float lineWidth = isBar
                ? 2f
                : isBeat ? 1.2f : 0.6f;

            DrawLine(
                painter,
                new Vector2(x, rect.yMin),
                new Vector2(x, rect.yMax),
                lineColor,
                lineWidth
            );
        }

        // horizontaal is pitch

        for (int row = 0; row <= rowCount; row++)
        {
            float y =
                rect.yMin + row * rowHeight;

            DrawLine(
                painter,
                new Vector2(rect.xMin, y),
                new Vector2(rect.xMax, y),
                new Color(0.34f, 0.38f, 0.45f),
                0.7f
            );
        }
    }

    private void DrawNote(
    Painter2D painter,
    PlacedNote note,
    float cellWidth,
    float rowHeight,
    Color color,
    bool hasOverlap)
    {
        if (note.Step < 0 || note.Step >= TotalSteps)
            return;

        int row =
            (rowCount - 1) -
            (note.MidiPitch - lowestMidi);

        if (row < 0 || row >= rowCount)
            return;

        int maxLength = TotalSteps - note.Step;

        int length = Mathf.Clamp(
            note.LengthSteps,
            1,
            maxLength
        );

        Rect noteRect = new Rect(
            note.Step * cellWidth + 2,
            row * rowHeight + 2,
            Mathf.Max(1, length * cellWidth - 4),
            Mathf.Max(1, rowHeight - 4)
        );

        FillRect(
            painter,
            noteRect,
            color
        );
    }

    private void OnPointerDown(PointerDownEvent evt)
    {
        if (evt.button != 0)
            return;

        Rect rect = contentRect;

        if (rect.width <= 0 || rect.height <= 0)
            return;

        Vector2 position = evt.localPosition;

        if (
            position.x < rect.xMin ||
            position.x >= rect.xMax ||
            position.y < rect.yMin ||
            position.y >= rect.yMax
        )
            return;

        float cellWidth = rect.width / TotalSteps;
        float rowHeight = rect.height / rowCount;

        int step = Mathf.FloorToInt(
            (position.x - rect.xMin) / cellWidth
        );

        int row = Mathf.FloorToInt(
            (position.y - rect.yMin) / rowHeight
        );

        int midiNote =
            lowestMidi + (rowCount - 1 - row);

        CellClicked?.Invoke(step, midiNote);

        evt.StopPropagation();
    }

    private void FillRect(
        Painter2D painter,
        Rect rect,
        Color color
    )
    {
        painter.fillColor = color;

        painter.BeginPath();

        painter.MoveTo(
            new Vector2(rect.xMin, rect.yMin)
        );

        painter.LineTo(
            new Vector2(rect.xMax, rect.yMin)
        );

        painter.LineTo(
            new Vector2(rect.xMax, rect.yMax)
        );

        painter.LineTo(
            new Vector2(rect.xMin, rect.yMax)
        );

        painter.ClosePath();
        painter.Fill();
    }

    private void DrawLine(
        Painter2D painter,
        Vector2 start,
        Vector2 end,
        Color color,
        float width
    )
    {
        painter.strokeColor = color;
        painter.lineWidth = width;

        painter.BeginPath();
        painter.MoveTo(start);
        painter.LineTo(end);
        painter.Stroke();
    }
}