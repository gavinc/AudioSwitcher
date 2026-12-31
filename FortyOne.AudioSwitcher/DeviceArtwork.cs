using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FortyOne.AudioSwitcher
{
    internal static class DeviceArtwork
    {
        private static readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();
        private static readonly object sync = new object();
        internal static string Kind(string name, string adapter, string fallback, bool capture)
        {
            var text = ((name ?? "") + " " + (adapter ?? "")).ToLowerInvariant();
            if (text.Contains("speakerphone") || (text.Contains("jabra") && text.Contains("speak"))) return "speakerphone";
            if (text.Contains("pixel buds") || text.Contains("earbuds") || text.Contains("g fits") || text.Contains("g-fits")) return text.Contains("headset") || text.Contains("hands-free") ? "earbuds-call" : "earbuds";
            if (text.Contains("nvidia broadcast")) return "broadcast";
            if (text.Contains("voicemeeter")) return "mixer";
            if (text.Contains("virtual desktop") || text.Contains("bigscreen")) return "vr";
            if (text.Contains("steam streaming")) return "remote";
            if (text.Contains("cable")) return "cable";
            if (text.Contains("digital") || text.Contains("s/pdif")) return "digital";
            if (text.Contains("webcam") || text.Contains("usb2.0 mic") || text.Contains("splitcam")) return "webcam";
            if (text.Contains("droidcam")) return "phone";
            if (text.Contains("usb audio codec")) return "interface";
            if (text.Contains("headset")) return "headset";
            if (text.Contains("headphone")) return "headphones";
            if (text.Contains("high definition audio") && !text.Contains("realtek")) return "monitor";
            switch ((fallback ?? "").ToLowerInvariant()) {
                case "headphones": return "headphones"; case "headset": return "headset";
                case "monitor": return "monitor"; case "phone": return "phone";
                case "digital": return "digital"; case "stereomix": return "mixer";
                case "linein": return "cable"; case "desktopmicrophone": return "microphone";
            }
            return capture ? "microphone" : "speakers";
        }
        private static string InstalledIcon(string kind)
        {
            if (kind == "broadcast") return @"C:\Program Files\NVIDIA Corporation\NVIDIA Broadcast\NVIDIA Broadcast UI.exe";
            if (kind == "mixer") return @"C:\Program Files (x86)\VB\Voicemeeter\voicemeeterpro.exe";
            if (kind == "remote") {
                var root = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                return root == null ? null : Path.Combine(root, "steam.exe");
            }
            return null;
        }
        // Returned images are shared immutable cache entries. Callers do not dispose them.
        internal static Bitmap Image(string kind, int size, bool capture = false, string badges = "")
        {
            var key = kind + ":" + size + ":" + capture + ":" + badges;
            lock(sync) {
                Bitmap result;
                if (images.TryGetValue(key, out result)) return result;
                result = Draw(kind, size);
                var installed = InstalledIcon(kind);
                if (installed != null && File.Exists(installed)) {
                    try { using(var icon = Icon.ExtractAssociatedIcon(installed)) using(var g = Graphics.FromImage(result)) { g.Clear(Color.Transparent); g.DrawIcon(icon, new Rectangle(0,0,size,size)); } }
                    catch (ArgumentException) { } catch (System.ComponentModel.Win32Exception) { }
                }
                using (var g = Graphics.FromImage(result)) {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(size / 32f, size / 32f);
                    if (capture && kind != "microphone") { using(var b = new SolidBrush(Color.FromArgb(245,255,255,255))) g.FillEllipse(b,19,18,13,14); Microphone(g,22,20,0.42f); }
                    if (badges.Contains("f")) { using(var b=new SolidBrush(Color.Goldenrod)) g.FillPolygon(b,new[]{new PointF(25,0),new PointF(27,4),new PointF(32,4),new PointF(28,7),new PointF(29,12),new PointF(25,9),new PointF(21,12),new PointF(22,7),new PointF(18,4),new PointF(23,4)}); }
                    if (badges.Contains("e") || badges.Contains("c")) {
                        using(var b=new SolidBrush(badges.Contains("e") ? Color.FromArgb(32,146,87) : Color.FromArgb(32,111,193))) g.FillEllipse(b,0,20,12,12);
                        using(var pen=new Pen(Color.White,1.7f)) { g.DrawLines(pen,new[]{new PointF(3,26),new PointF(5,28),new PointF(9,24)}); }
                    }
                    if (badges.Contains("d")) { using(var brush=new SolidBrush(Color.FromArgb(135,SystemColors.Control))) g.FillRectangle(brush,0,0,32,32); }
                }
                images.Add(key,result); return result;
            }
        }
        private static void Microphone(Graphics g, float x, float y, float scale)
        {
            var state=g.Save(); g.TranslateTransform(x,y); g.ScaleTransform(scale,scale);
            using(var dark=new SolidBrush(Color.FromArgb(45,68,88))) using(var pen=new Pen(Color.FromArgb(45,68,88),2)) {
                g.FillEllipse(dark,5,1,10,16); g.DrawArc(pen,2,6,16,15,0,180); g.DrawLine(pen,10,21,10,27);g.DrawLine(pen,4,27,16,27);
            } g.Restore(state);
        }
        private static Bitmap Draw(string kind, int size)
        {
            var bmp=new Bitmap(size,size,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(bmp)) using(var ink=new Pen(Color.FromArgb(45,64,82),1.7f))
            using(var dark=new SolidBrush(Color.FromArgb(45,64,82))) using(var blue=new SolidBrush(Color.FromArgb(49,132,197)))
            using(var pale=new SolidBrush(Color.FromArgb(224,237,245))) using(var white=new SolidBrush(Color.White))
            using(var thickInk=new Pen(Color.FromArgb(45,64,82),3)) using(var thickBlue=new Pen(Color.FromArgb(49,132,197),3))
            using(var mediumBlue=new Pen(Color.FromArgb(49,132,197),2)) using(var boldBlue=new Pen(Color.FromArgb(49,132,197),4))
            using(var whiteLine=new Pen(Color.White,2)) using(var thinInk=new Pen(Color.FromArgb(45,64,82),2))
            using(var broadcastLine=new Pen(Color.FromArgb(83,161,38),2)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(size/32f,size/32f);
                switch(kind) {
                    case "earbuds": case "earbuds-call":
                        foreach(var x in new[]{3,18}) { g.FillEllipse(pale,x,5,11,15);g.DrawEllipse(ink,x,5,11,15);g.FillEllipse(white,x+2,6,7,10);g.FillEllipse(dark,x+3,10,4,5);g.FillRectangle(pale,x+4,18,4,7);g.DrawLine(ink,x+4,23,x+8,23); }
                        if(kind=="earbuds-call") { using(var p=new Pen(Color.FromArgb(35,146,98),2)) {g.DrawArc(p,10,17,13,9,0,150);g.DrawLine(p,19,25,22,25);} }
                        break;
                    case "speakerphone":
                        g.FillEllipse(dark,2,8,28,20);g.FillEllipse(pale,4,7,24,17);g.DrawEllipse(ink,2,6,28,21);
                        for(int y=11;y<21;y+=3)for(int x=9;x<25;x+=3)g.FillEllipse(dark,x,y,1,1);
                        using(var p=new Pen(Color.FromArgb(20,174,116),2))g.DrawArc(p,4,8,24,16,8,165);g.FillEllipse(blue,14,23,4,2);break;
                    case "headset":case "headphones":
                        g.DrawArc(thickInk,5,3,22,25,180,180);g.FillRectangle(dark,3,14,7,13);g.FillRectangle(dark,23,14,7,13);g.FillRectangle(blue,5,16,3,9);g.FillRectangle(blue,25,16,3,9);
                        if(kind=="headset"){g.DrawArc(ink,14,16,14,13,0,100);g.FillEllipse(dark,14,27,6,3);}break;
                    case "vr":
                        g.DrawArc(thickInk,5,3,22,24,185,170);g.FillRectangle(dark,2,10,28,17);g.FillRectangle(pale,5,13,22,11);g.FillEllipse(blue,8,15,6,7);g.FillEllipse(blue,18,15,6,7);g.FillPolygon(white,new[]{new PointF(14,25),new PointF(16,21),new PointF(18,25)});break;
                    case "monitor":case "remote":
                        g.FillRectangle(dark,1,3,30,21);g.FillRectangle(pale,3,5,26,16);g.FillRectangle(dark,14,24,4,4);g.FillRectangle(dark,8,28,16,2);
                        if(kind=="remote"){g.DrawLine(mediumBlue,7,13,24,13);g.FillPolygon(blue,new[]{new PointF(20,8),new PointF(26,13),new PointF(20,18)});}break;
                    case "mixer":case "interface":
                        g.FillRectangle(dark,2,5,28,24);g.FillRectangle(pale,4,7,24,20);
                        for(int x=8;x<26;x+=8){g.DrawLine(ink,x,10,x,24);g.FillRectangle(blue,x-3,x==16?17:12,6,4);}break;
                    case "cable":
                        g.DrawBezier(thickBlue,6,12,2,32,30,31,25,10);g.FillRectangle(dark,2,3,8,11);g.FillRectangle(dark,21,3,8,11);g.FillRectangle(pale,4,0,4,5);g.FillRectangle(pale,23,0,4,5);break;
                    case "digital":
                        g.FillRectangle(dark,4,6,24,21);g.FillRectangle(pale,7,9,18,14);g.FillPolygon(dark,new[]{new PointF(10,11),new PointF(22,11),new PointF(22,19),new PointF(19,22),new PointF(13,22),new PointF(10,19)});using(var red=new SolidBrush(Color.Crimson))g.FillEllipse(red,13,13,6,6);break;
                    case "microphone":case "broadcast": Microphone(g,6,1,1);if(kind=="broadcast")g.DrawArc(broadcastLine,2,5,28,17,290,130);break;
                    case "webcam":g.FillRectangle(dark,2,6,28,17);g.FillEllipse(pale,10,7,13,13);g.FillEllipse(blue,13,10,7,7);g.FillRectangle(dark,12,24,8,5);break;
                    case "phone":g.FillRectangle(dark,8,1,16,30);g.FillRectangle(pale,10,5,12,21);g.FillEllipse(white,15,28,2,2);break;
                    case "settings":g.FillEllipse(dark,3,3,26,26);for(int i=0;i<8;i++){var st=g.Save();g.TranslateTransform(16,16);g.RotateTransform(45*i);g.FillRectangle(dark,-3,-16,6,7);g.Restore(st);}g.FillEllipse(white,10,10,12,12);g.FillEllipse(blue,13,13,6,6);break;
                    case "keyboard":g.FillRectangle(dark,1,6,30,21);for(int y=10;y<22;y+=5)for(int x=4;x<29;x+=5)g.FillRectangle(pale,x,y,3,3);break;
                    case "info":g.FillEllipse(blue,2,2,28,28);g.FillEllipse(white,14,7,4,4);g.FillRectangle(white,14,14,4,10);break;
                    case "add":g.FillRectangle(blue,13,4,6,24);g.FillRectangle(blue,4,13,24,6);break;
                    case "remove":g.FillRectangle(dark,8,9,16,20);g.FillRectangle(blue,5,5,22,3);g.FillRectangle(dark,12,2,8,3);g.DrawLine(whiteLine,13,13,13,25);g.DrawLine(whiteLine,19,13,19,25);break;
                    case "edit":g.FillPolygon(blue,new[]{new PointF(6,21),new PointF(22,4),new PointF(28,10),new PointF(12,27)});g.FillPolygon(dark,new[]{new PointF(4,29),new PointF(6,21),new PointF(12,27)});break;
                    case "up":case "down":var points=new[]{new PointF(16,3),new PointF(29,16),new PointF(21,16),new PointF(21,29),new PointF(11,29),new PointF(11,16),new PointF(3,16)};if(kind=="down")points=points.Select(p=>new PointF(p.X,32-p.Y)).ToArray();g.FillPolygon(blue,points);break;
                    case "save":g.FillRectangle(blue,4,3,24,26);g.FillRectangle(white,9,4,14,8);g.FillRectangle(pale,9,19,14,10);g.FillRectangle(dark,19,5,3,5);break;
                    case "undo":g.DrawArc(boldBlue,8,7,20,20,210,270);g.FillPolygon(blue,new[]{new PointF(3,5),new PointF(16,5),new PointF(3,18)});break;
                    case "exit":g.DrawArc(thickInk,4,4,24,24,300,300);g.DrawLine(thickBlue,16,1,16,17);break;
                    case "app":case "routing":g.FillPolygon(blue,new[]{new PointF(3,12),new PointF(14,12),new PointF(14,7),new PointF(23,16),new PointF(14,25),new PointF(14,20),new PointF(3,20)});g.DrawArc(thinInk,20,4,9,24,280,155);break;
                    default:g.FillRectangle(dark,3,4,11,25);g.FillRectangle(dark,19,4,11,25);g.FillEllipse(pale,5,14,7,10);g.FillEllipse(pale,21,14,7,10);g.FillEllipse(blue,7,7,3,3);g.FillEllipse(blue,23,7,3,3);break;
                }
            }return bmp;
        }
        internal static Icon IconFor(string kind, bool capture = false)
        {
            var bitmap=Image(kind,32,capture);var handle=bitmap.GetHicon();
            try { using(var original=Icon.FromHandle(handle)) return (Icon)original.Clone(); }
            finally { DestroyIcon(handle); }
        }
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        internal static void WriteApplicationIcon(string path)
        {
            var sizes=new[]{16,24,32,48,64,128,256};
            var pngs=sizes.Select(s=>{using(var bmp=Draw("app",s))using(var stream=new MemoryStream()){bmp.Save(stream,ImageFormat.Png);return stream.ToArray();}}).ToArray();
            using(var writer=new BinaryWriter(File.Create(path))){writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++){writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)0);writer.Write((byte)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(pngs[i].Length);writer.Write(offset);offset+=pngs[i].Length;}foreach(var png in pngs)writer.Write(png);
            }
        }
        internal static void ButtonIcon(Button button, string action)
        { button.Image=Image(action,16);button.ImageAlign=ContentAlignment.MiddleLeft;button.TextImageRelation=TextImageRelation.ImageBeforeText; }
        internal static string ActionKind(string title)
        {
            if(title.StartsWith("Add"))return "add";if(title.StartsWith("Remove")||title.StartsWith("Delete"))return "remove";
            if(title.StartsWith("Save"))return "save";if(title.StartsWith("Discard"))return "undo";
            if(title.Contains("up"))return "up";if(title.Contains("down"))return "down";return "edit";
        }
        internal static void Navigation(TabControl tabs)
        {
            if(tabs.ImageList==null){tabs.ImageList=new ImageList{ImageSize=new Size(16,16),ColorDepth=ColorDepth.Depth32Bit};foreach(var key in new[]{"routing","app","speakers","microphone","settings","keyboard","info"})tabs.ImageList.Images.Add(key,Image(key,16));tabs.Disposed+=(s,e)=>tabs.ImageList.Dispose();}
            foreach(TabPage page in tabs.TabPages){var title=page.Text.ToLowerInvariant();page.ImageKey=title.Contains("general")?"routing":title.Contains("application")?"app":title.Contains("playback")?"speakers":title.Contains("recording")?"microphone":title.Contains("settings")?"settings":title.Contains("hotkey")?"keyboard":"info";}
        }
        internal static void DeviceGrid(DataGridView grid)
        {
            foreach(DataGridViewColumn column in grid.Columns)if(column.Name=="Playback"||column.Name=="Microphone"||column.Name=="Device")column.DefaultCellStyle.Padding=new Padding(26,0,0,0);
            grid.EditingControlShowing += (s,e) => {
                var combo=e.Control as ComboBox; if(combo==null || grid.CurrentCell==null)return;
                combo.DrawItem -= DrawDeviceChoice;
                var column=grid.Columns[grid.CurrentCell.ColumnIndex].Name;
                if(column!="Playback"&&column!="Microphone"&&column!="Device"){combo.DrawMode=DrawMode.Normal;return;}
                combo.Tag=column=="Microphone"||(column=="Device"&&Convert.ToString(grid.CurrentRow.Cells["Direction"].Value)=="Capture");
                combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=Math.Max(22,combo.Font.Height+6);combo.DrawItem+=DrawDeviceChoice;
            };
            grid.CellPainting+=(s,e)=>{
                if(e.RowIndex<0||e.ColumnIndex<0)return;var column=grid.Columns[e.ColumnIndex].Name;
                if(column!="Playback"&&column!="Microphone"&&column!="Device")return;
                e.Paint(e.ClipBounds,DataGridViewPaintParts.All);
                var label=Convert.ToString(e.FormattedValue);if(!string.IsNullOrWhiteSpace(label)){var capture=column=="Microphone"||(column=="Device"&&Convert.ToString(grid.Rows[e.RowIndex].Cells["Direction"].Value)=="Capture");e.Graphics.DrawImage(Image(Kind(label,"","",capture),20,capture),e.CellBounds.X+3,e.CellBounds.Y+(e.CellBounds.Height-20)/2,20,20);}e.Handled=true;
            };
        }
        private static void DrawDeviceChoice(object sender, DrawItemEventArgs e)
        {
            if(e.Index<0)return;
            var combo=(ComboBox)sender;var text=Convert.ToString(combo.Items[e.Index]);var capture=combo.Tag is bool && (bool)combo.Tag;
            e.DrawBackground();e.Graphics.DrawImage(Image(Kind(text,"","",capture),20,capture),e.Bounds.X+2,e.Bounds.Y+(e.Bounds.Height-20)/2,20,20);
            TextRenderer.DrawText(e.Graphics,text,combo.Font,new Rectangle(e.Bounds.X+26,e.Bounds.Y,e.Bounds.Width-26,e.Bounds.Height),e.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }

    }
}
