namespace ConnectivityManager;

static class Icons
{
    // 0 folder, 1 server (idle), 2 web, 3 server (connected)
    public static ImageList Make()
    {
        var il = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(16, 16) };
        il.Images.Add(Draw(g => { g.FillRectangle(Brushes.LightSkyBlue, 1, 2, 6, 3); g.FillRectangle(Brushes.SteelBlue, 1, 4, 14, 10); }));
        il.Images.Add(Monitor(Color.DimGray));
        il.Images.Add(Draw(g =>
        {
            using var p = new Pen(Color.RoyalBlue, 1.5f);
            g.DrawEllipse(p, 1, 1, 13, 13); g.DrawLine(p, 1, 8, 14, 8); g.DrawEllipse(p, 5, 1, 5, 13);
        }));
        il.Images.Add(Monitor(Color.ForestGreen));
        return il;
    }

    static Bitmap Monitor(Color c) => Draw(g =>
    {
        using var b = new SolidBrush(c);
        g.FillRectangle(b, 1, 2, 14, 9);
        g.FillRectangle(Brushes.LightSteelBlue, 2, 3, 12, 7);
        g.FillRectangle(b, 6, 11, 4, 2);
        g.FillRectangle(b, 4, 13, 8, 2);
    });

    static Bitmap Draw(Action<Graphics> a)
    {
        var bmp = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bmp);
        a(g);
        return bmp;
    }
}
