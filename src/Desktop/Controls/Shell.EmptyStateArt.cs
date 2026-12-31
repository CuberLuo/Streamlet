using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Shape = System.Windows.Shapes.Path;

namespace Streamlet
{
    public partial class Shell
    {
        static Shape Vector(string data, string fill, string stroke = null, double thickness = 1.5)
        {
            return new Shape { Data = Geometry.Parse(data),
                               Fill = fill == null ? null : B(fill),
                               Stroke = stroke == null ? null : B(stroke),
                               StrokeThickness = thickness,
                               StrokeStartLineCap = PenLineCap.Round,
                               StrokeEndLineCap = PenLineCap.Round,
                               StrokeLineJoin = PenLineJoin.Round };
        }

        static FrameworkElement Art()
        {
            var c = new Canvas { Width = 178, Height = 112, HorizontalAlignment = HorizontalAlignment.Center };
            Add(c, Vector("M18,94 Q9,81 29,61 C50,37 59,10 94,14 C128,18 120,38 149,57 Q178,76 153,94 Z", "#F0F4FF"));
            Add(c, Vector("M14,95 H165 M5,95 H9 M169,95 H174", null, "#D5DFFF"));
            Add(c, Vector("M45,47 Q43,41 51,39 L118,27 Q126,26 127,33 L134,77 L51,83 Z", "#BFCFFF"));
            Add(c, Vector("M56,32 Q56,26 63,26 H129 Q137,26 137,34 V80 H56 Z", "#D8E2FF", "#BDCEFF"));
            var hero = Box(null, White, "#9EB4FC", 9);
            hero.Width = 89;
            hero.Height = 58;
            Canvas.SetLeft(hero, 43);
            Canvas.SetTop(hero, 37);
            Add(c, hero);
            var screen = Box(null, "#EAF0FF", null, 5);
            screen.Width = 74;
            screen.Height = 35;
            Canvas.SetLeft(screen, 50.5);
            Canvas.SetTop(screen, 44.5);
            Add(c, screen);
            Add(c, Vector("M81,55 Q81,52 84,54 L95,60 Q98,62 95,64 L84,70 Q81,72 81,69 Z", "#6C8DFC"));
            Add(c, Vector("M53,87 H110", null, "#D1DCFF", 3));
            Add(c, Vector("M53,87 H76", null, "#7295FF", 3));
            Add(c, Vector("M126,65 A18,18 0 1 1 125.99,65 Z", Blue, White, 2.4));
            Add(c, Vector("M126,75 V90 M119,83 L126,90 133,83", null, White, 2.5));
            Add(c, Vector("M33,22 V32 M28,27 H38 M150,39 V46 M146.5,42.5 H153.5", null, "#88A3FF", 2));
            Add(c, Vector("M23,62 a3,3 0 1 0 .01,0 M119,11 a2,2 0 1 0 .01,0", "#9AB4FF"));
            return c;
        }
    }
}
