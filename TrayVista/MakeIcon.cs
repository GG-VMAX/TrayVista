using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Collections.Generic;
class MakeIcon {
    [STAThread] static void Main() {
        var art=File.ReadAllText("Logo.xaml");
        Write("Logo.ico",art,new[]{16,20,24,32,40,48,64,96,128,256});
        var dots=art.Substring(0,art.IndexOf("</Rectangle>",StringComparison.Ordinal))+"</Rectangle>";
        foreach(int x in new[]{11,27,43})
            dots+="<Ellipse Canvas.Left='"+x+"' Canvas.Top='27' Width='10' Height='10' Fill='White'/>";
        Write("Opening.ico",dots+"</Canvas>",new[]{16,20,24,32,40,48,64});
    }
    static void Write(string file,string art,int[] sizes){
        using (var w = new BinaryWriter(File.Create(file))) {
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            var images=new List<byte[]>();
            foreach(int size in sizes) {
                var element=(FrameworkElement)XamlReader.Parse(art);
                element.Measure(new Size(64,64));element.Arrange(new Rect(0,0,64,64));element.UpdateLayout();
                var bmp=new RenderTargetBitmap(size,size,size*1.5,size*1.5,PixelFormats.Pbgra32);
                bmp.Render(element);
                var enc=new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var mem = new MemoryStream()) {
                    enc.Save(mem);
                    byte[] data=mem.ToArray();
                    images.Add(data);
                    w.Write((byte)size);w.Write((byte)size);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                    w.Write(data.Length);w.Write(offset);offset+=data.Length;
                }
            }
            foreach (var data in images) w.Write(data);
        }
    }
}
