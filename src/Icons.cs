using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ConsistMaker
{
    /// <summary>Segoe Fluent Icons / Segoe MDL2 Assets glyphs (both ship with Windows 10/11).</summary>
    public static class Icons
    {
        public static readonly FontFamily Font = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public const string Home = "", List = "", Bolt = "", Add = "", Edit = "", Repair = "",
            Info = "", Search = "", Folder = "", Ruler = "", Train = "", Map = "", Play = "",
            Help = "", Star = "", Undo = "", Redo = "", Save = "", Delete = "", Compare = "",
            Package = "", Chart = "", Warn = "", Link = "", Min = "", Max = "", Restore = "",
            Close = "", Wand = "", Wrench = "", Grid = "", Route = "", Swap = "", Parking = "",
            Bug = "", Mail = "", Coach = "", People = "", Check = "";

        public static TextBlock Glyph(string g, double size, Brush fg)
        {
            return new TextBlock { Text = g, FontFamily = Font, FontSize = size, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
        }
    }
}
