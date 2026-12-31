using System;
using System.Diagnostics;
using System.Windows.Forms;
using Velopack;

namespace FortyOne.AudioSwitcher
{
    public partial class UpdateForm : Form
    {
        private readonly UpdateInfo update;
        public UpdateForm(UpdateInfo info)
        {
            InitializeComponent();update=info;
            Icon=DeviceArtwork.IconFor("app");
            label1.Text="AudioSwitcher "+info.TargetFullRelease.Version+" is available";
            label2.Text="Download and install this release, then restart AudioSwitcher. Your saved routing rules and preferences are retained.";
            label2.MaximumSize=new System.Drawing.Size(250,0);label2.Top=35;
            linkLabel1.Text="Open GitHub Releases";linkLabel1.Top=154;
            toolTip1.SetToolTip(linkLabel1,ReleaseUpdates.Releases);
            btnUpdateNow.Text="Install update";btnUpdateNow.Top=105;
            lblChangeLog.Text="Release notes";lblChangeLog.Top=186;
            button1.Top=215;Height=290;
        }
        private void linkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) { Process.Start(ReleaseUpdates.Releases); }
        private void button1_Click(object sender, EventArgs e) { Close(); }
        private async void btnUpdateNow_Click(object sender, EventArgs e)
        {
            btnUpdateNow.Enabled=false;button1.Enabled=false;
            try {
                await ReleaseUpdates.DownloadAsync(update,p=>{
                    if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)(()=>btnUpdateNow.Text="Downloading "+p+"%"));
                });
                btnUpdateNow.Text="Restarting...";
                ReleaseUpdates.ApplyAndRestart(update);
            } catch(Exception error) {
                ReleaseUpdates.Log(error.ToString());
                MessageBox.Show(this,error.Message,"Update could not be installed");
                btnUpdateNow.Text="Retry update";btnUpdateNow.Enabled=true;button1.Enabled=true;
            }
        }
        private void label3_Click(object sender, EventArgs e) { Process.Start(ReleaseUpdates.Releases); }
    }
}
