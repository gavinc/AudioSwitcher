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
            return DeviceArtworkRenderer.Kind(name, adapter, fallback, capture);
        }
        // Shared original artwork lives in AudioSwitcher.Core so WinUI can render the same images.
        internal static Bitmap Image(string kind, int size, bool capture = false, string badges = "")
        {
            return DeviceArtworkRenderer.Image(kind, size, capture, badges);
        }
        internal static Icon IconFor(string kind, bool capture = false)
        {
            return DeviceArtworkRenderer.IconFor(kind, capture);
        }
        internal static void WriteApplicationIcon(string path)
        {
            DeviceArtworkRenderer.WriteApplicationIcon(path);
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
