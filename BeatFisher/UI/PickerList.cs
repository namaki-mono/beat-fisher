using System.Collections.Generic;
using System.Linq;
using BeatSaberMarkupLanguage.Components;
using HMUI;
using UnityEngine;

namespace BeatFisher.UI
{
    /// <summary>
    /// The drop-down list under a picker's name (tackle box, rod card): one row per item in its color, locked ones
    /// grayed with a note ("Lv 6"), the one on display selected and scrolled into view.
    /// </summary>
    internal static class PickerList
    {
        public static readonly Color LockedColor = new Color(0.5f, 0.55f, 0.62f);

        /// <summary>A row: the item's name and color, and for a locked one the note shown grayed after it.</summary>
        public struct Row
        {
            public string Name;
            public Color Color;
            public string LockedNote;

            public Row(string name, Color color, string lockedNote = null)
            {
                Name = name;
                Color = color;
                LockedNote = lockedNote;
            }
        }

        public static void Fill(CustomListTableData list, IReadOnlyList<Row> rows, int selected)
        {
            list.Data = rows.Select(r => new CustomListTableData.CustomCellInfo(Text(r))).ToList();
            list.TableView.ReloadData();
            if (selected < 0 || selected >= rows.Count) return;
            list.TableView.SelectCellWithIdx(selected, false);
            list.TableView.ScrollToCellWithIdx(selected, TableView.ScrollPositionType.Center, false);
        }

        private static string Text(Row row) => row.LockedNote == null
            ? $"<color={Hex(row.Color)}>{row.Name}</color>"
            : $"<color={Hex(LockedColor)}>{row.Name} · {row.LockedNote}</color>";

        private static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);
    }
}
