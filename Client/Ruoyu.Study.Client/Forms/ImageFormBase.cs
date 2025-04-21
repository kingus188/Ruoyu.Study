using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public class ImageFormBase : Form
{
    private byte[] _imageBytes;
    private Panel _contentPanel;
    private PictureBox _pictureBox;

    protected virtual Panel GetContentPanel()
    {
        if(_contentPanel != null) return _contentPanel;

        foreach (var item in this.Controls)
        {
            if (item is not Panel panel) continue;
            foreach(var subItem in panel.Controls)
            {
                if (subItem is not PictureBox picBox) continue;
                _pictureBox = picBox;
                _contentPanel = panel;
                return _contentPanel;
            }
        }

        throw new EntryPointNotFoundException();
    }

    protected virtual PictureBox GetPictureBox()
    {
        if(_pictureBox != null) return _pictureBox;
        var pal = GetContentPanel();
        foreach(var item in pal.Controls)
        {
            if (item is not PictureBox picBox) continue;
            return picBox;
        }

        throw new EntryPointNotFoundException();
    }

    protected virtual void SetFormMinMaxSize()
    {
        MaximumSize = new Size(1280, 960);
        MinimumSize = new Size(280, 100);
    }

    public IReadOnlyList<byte> ImageBytes => _imageBytes;

    public void ShowImageByPath(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var bytes = File.ReadAllBytes(path);
        ShowImage(bytes);
    }

    public void ShowImageByBase64String(string base64)
    {
        if (string.IsNullOrEmpty(base64)) return;
        var bytes = Convert.FromBase64String(base64);
        ShowImage(bytes);
    }

    public void ShowImage(byte[] bytes)
    {
        SetFormMinMaxSize();

        var pal = GetContentPanel();
        var picBox = GetPictureBox();
        picBox.Location = new Point(0, 0);
        pal.Dock = DockStyle.Fill;
        pal.AutoScroll = true;

        if (picBox.Image != null)
        {
            picBox.Image.Dispose();
            picBox.Image = null;
        }

        using var ms = new MemoryStream();
        ms.Write(bytes, 0, bytes.Length);
        picBox.Image = Image.FromStream(ms);

        picBox.Height = picBox.Image.Height;
        picBox.Width = picBox.Image.Width;

        _imageBytes = bytes;
        SetFormSize(pal, picBox);
    }

    private void SetFormSize(Panel pal, PictureBox picBox)
    {
        this.StartPosition = FormStartPosition.CenterParent;

        if (pal.Height > picBox.Height)
        {
            var height = this.Height - (pal.Height - picBox.Height);
            this.Height = height < this.MinimumSize.Height ? this.MinimumSize.Height : height;
        }
        else
        {
            var height = this.Height + (picBox.Height - pal.Height);
            this.Height = height > this.MaximumSize.Height ? this.MaximumSize.Height : height;
        }

        if (pal.Width > picBox.Width)
        {
            var width = this.Width - (pal.Width - picBox.Width);
            this.Width = width < this.MinimumSize.Width ? this.MinimumSize.Width : width;
        }
        else
        {
            var width = this.Width + (picBox.Width - pal.Width);
            this.Width = width > this.MaximumSize.Width ? this.MaximumSize.Width : width;
        }
    }
}