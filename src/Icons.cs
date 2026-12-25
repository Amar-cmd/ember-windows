using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Shapes;
using System.Windows.Automation;

namespace Ember
{
    partial class Studio
    {
        const string ArrowIcon = "M3,3 L21,10 13,13 10,21 Z";
        const string BoardIcon = "M4,5 H20 Q22,5 22,7 V17 Q22,19 20,19 H4 Q2,19 2,17 V7 Q2,5 4,5 Z M6,9 h.2 M10,9 h.2 M14,9 h.2 M18,9 h.2 M6,12 h.2 M10,12 h.2 M14,12 h.2 M18,12 h.2 M8,15.5 H16";
        const string PowerIcon = "M12,2 V11 M6,5 A9,9 0 1 0 18,5";
        const string ResetIcon = "M3,4 V10 H9 M3,10 A9,9 0 1 1 5,18";
        static readonly string[] symbols = {
            ArrowIcon + " M12,2 V4 M18,6 L20,4 M2,13 H4",
            "M20.5,13 A8.5,8.5 0 1 1 3.5,13 A8.5,8.5 0 1 1 20.5,13 M12,9 V13 L15,15 M10,1.5 H14 M19,6 L21,4",
            "M7,6 H3 M6,11 H1 M15,2 Q8,2 8,9 V15 Q8,22 15,22 Q22,22 22,15 V9 Q22,2 15,2 Z M15,6 V10",
            "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M17,7 L14,14 7,17 10,10 Z",
            "M4,10 A6,6 0 1 1 13,13 M8,10 V17 L5,15 Q2,14 3,17 L8,22 H18 Q21,21 21,18 V14 Q21,12 18,12 L12,11 V8 Q10,5 8,8 Z",
            "M2,4 H22 V17 H2 Z M12,17 V21 M8,21 H16 M6,13 L10,9 13,12 18,7",
            "M4,8 Q8,3 12,8 T20,8 M4,13 Q8,8 12,13 T20,13 M4,18 Q8,13 12,18 T20,18",
            "M3,4 H16 V16 H3 Z M3,8 H16 M9,19 V21 H21 V10 H19",
            "M5,3 H19 Q21,3 21,5 V15 Q21,17 19,17 H5 Q3,17 3,15 V5 Q3,3 5,3 Z M2,20 H22 M9,8 V12 Q9,14 12,14 Q15,14 15,12 V8 M12,6 V10",
            "M2,10 V14 M6,6 V18 M10,2 V22 M14,8 V16 M18,5 V19 M22,10 V14"
        };

        static FrameworkElement Glyph(Button host, string geometry, double size)
        {
            var stroke = new Path {
                Data = Geometry.Parse(geometry), StrokeThickness = 1.75,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            stroke.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = host });
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(stroke);
            return new Viewbox { Width = size, Height = size, Child = canvas };
        }
        static void Decorate(Button host, string path, string title, string hint, bool tile = false)
        {
            var stack = new StackPanel { Orientation = tile ? Orientation.Vertical : Orientation.Horizontal };
            stack.Children.Add(Glyph(host, path, tile ? 23 : 17));
            if (title.Length > 0)
                stack.Children.Add(new TextBlock { Text = title, TextAlignment = TextAlignment.Center,
                    Margin = tile ? new Thickness(0, 7, 0, 0) : new Thickness(8, 0, 0, 0),
                    FontSize = tile ? 12.5 : 14, VerticalAlignment = VerticalAlignment.Center });
            host.Content = stack;
            host.ToolTip = hint;
            AutomationProperties.SetName(host, title.Length == 0 || tile ? hint : title);
        }
        void SetIcons()
        {
            Decorate(Find<Button>("CursorsTab"), ArrowIcon, "Cursors", "Cursor set");
            Decorate(Find<Button>("LightsTab"), BoardIcon, "Lighting", "Keyboard light");
            Decorate(Find<Button>("StartupTab"), PowerIcon, "Startup", "Startup and tray");
            Decorate(Find<Button>("Scan"), ResetIcon, "", "Rescan for keyboards");
            Decorate(Find<Button>("Reset"), ResetIcon, "", "Reset design");
            Decorate(Find<Button>("DefaultEffect"), ResetIcon, "Reset", "Reset this effect");
            Decorate(Find<Button>("Export"), "M12,3 V15 M7,10 L12,15 17,10 M3,15 V21 H21 V15", "Export", "Save a cursor or PNG");
            Decorate(Find<Button>("MatchGlow"), ArrowIcon, "", "Copy cursor color");
            Decorate(Find<Button>("SendToTray"), "M12,2 V14 M7,9 L12,14 17,9 M2,13 V20 H22 V13", "Minimize to tray", "Run in the background");
            Decorate(Find<Button>("Role0"), ArrowIcon, "Arrow", "Normal select");
            Decorate(Find<Button>("Role1"), symbols[4], "Link hand", "Link select");
            Decorate(Find<Button>("Role2"), "M22,12 A10,10 0 1 1 12,2 M16,3 L18,4", "Busy", "Loading");
            Decorate(Find<Button>("Role3"), "M2,2 L16,8 10,10 8,16 Z M22,17 A5,5 0 1 1 17,12", "Working", "Background work");
        }
    }
}
