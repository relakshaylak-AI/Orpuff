using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal static class ExportIcon {
    static void Main(string[] args) {
        File.Copy(args[1],args[0]);
        using(var input=new BinaryReader(File.OpenRead(args[0]))) {
            input.BaseStream.Position=4;
            int count=input.ReadUInt16();
            input.BaseStream.Position=6+16*(count-1)+8;
            int length=input.ReadInt32(),offset=input.ReadInt32();
            input.BaseStream.Position=offset;
            using(var stream=new MemoryStream(input.ReadBytes(length)))
            using(var cloud=new Bitmap(stream))
            using(var header=new Bitmap(768,256))
            using(var g=Graphics.FromImage(header))
            using(var font=new Font("Segoe UI Black",132,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(Color.FromArgb(34,25,89))) {
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawImageUnscaled(cloud,0,0);
                g.DrawString("Orpuff",font,brush,255,34);
                header.Save(args[2],ImageFormat.Png);
            }
        }
    }
}
