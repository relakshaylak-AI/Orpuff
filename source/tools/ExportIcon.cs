using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Build Windows icon frames and a compact header resource from the transparent logo.
internal static class ExportIcon
{
    static byte[] Render(Bitmap logo, Rectangle crop, int width, int height)
    {
        using(var frame=new Bitmap(width,height))
        using(var buffer=new MemoryStream()) {
            using(var g=Graphics.FromImage(frame)) {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(logo,new Rectangle(0,0,width,height),crop,GraphicsUnit.Pixel);
            }
            frame.Save(buffer,ImageFormat.Png);
            return buffer.ToArray();
        }
    }
    static void Main(string[] args)
    {
        using(var logo=new Bitmap(args[1]))
        using(var writer=new BinaryWriter(File.Open(args[0],FileMode.CreateNew))) {
            if(logo.Width!=2020 || logo.Height!=779 || logo.GetPixel(0,0).A!=0)
                throw new InvalidDataException("Check Kiki.png dimensions and transparency.");
            File.WriteAllBytes(args[2],Render(logo,new Rectangle(324,45,1371,721),513,270));
            int[] sizes={16,20,24,32,40,48,64,96,128,256};
            writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            var frames=new byte[sizes.Length][];
            for(int i=0;i<sizes.Length;i++) {
                int size=sizes[i];
                frames[i]=Render(logo,new Rectangle(329,42,734,730),size,size);
                writer.Write((byte)(size%256)); writer.Write((byte)(size%256));
                writer.Write((short)0); writer.Write((short)1); writer.Write((short)32);
                writer.Write(frames[i].Length); writer.Write(offset);
                offset+=frames[i].Length;
            }
            foreach(var frame in frames) writer.Write(frame);
        }
    }
}
