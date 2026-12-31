using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        static Thickness M(double x = 0, double y = 0, double r = 0, double b = 0)
        {
            return new Thickness(x, y, r, b);
        }

        static T Add<T>(Panel host, T item, int col = 0, int row = 0)
            where T : UIElement
        {
            if (col != 0)
                Grid.SetColumn(item, col);
            if (row != 0)
                Grid.SetRow(item, row);
            host.Children.Add(item);
            return item;
        }

        static Grid Col(params double[] sizes)
        {
            var g = new Grid();
            foreach (var size in sizes)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = size < 0
                                                                           ? new GridLength(-size, GridUnitType.Star)
                                                                       : size == 0 ? GridLength.Auto
                                                                                   : new GridLength(size) });
            return g;
        }

        static Grid Rows(params double[] sizes)
        {
            var g = new Grid();
            foreach (var size in sizes)
                g.RowDefinitions.Add(new RowDefinition { Height = size < 0    ? new GridLength(-size, GridUnitType.Star)
                                                                  : size == 0 ? GridLength.Auto
                                                                              : new GridLength(size) });
            return g;
        }

        static StackPanel Stack(bool row = false)
        {
            return new StackPanel { Orientation = row ? Orientation.Horizontal : Orientation.Vertical };
        }
    }
}
