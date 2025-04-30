using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Base;

public class ImageFormBase : Form
{
    #region Fields
    private Panel _contentPanel;
    private PictureBox _pictureBox;

    private byte[] _imageBytes;
    protected object DataSourceItemObj;
    #endregion

    #region Property
    public IReadOnlyList<byte> ImageBytes => _imageBytes;

    public string ImageBase64
    {
        get
        {
            if (_imageBytes == null || _imageBytes.Length < 1)
            {
                return string.Empty;
            }

            return Convert.ToBase64String(_imageBytes);
        }
    }
    #endregion

    #region Protected
    protected virtual Panel GetContentPanel()
    {
        if(_contentPanel != null) return _contentPanel;

        foreach (var item in Controls)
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

    protected virtual void SetMinMaxSize()
    {
        MaximumSize = new Size(1280, 960);
        MinimumSize = new Size(280, 150);
    }

    protected void ShowImageByPath(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var bytes = File.ReadAllBytes(path);
        ShowImage(bytes);
    }

    protected void ShowImageByBase64String(string base64)
    {
        if (string.IsNullOrEmpty(base64)) return;
        var bytes = Convert.FromBase64String(base64);
        ShowImage(bytes);
    }

    protected void ShowImage(byte[] bytes)
    {
        SetMinMaxSize();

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
    #endregion

    private void SetFormSize(Panel pal, PictureBox picBox)
    {
        StartPosition = FormStartPosition.CenterParent;

        if (pal.Height > picBox.Height)
        {
            var height = Height - (pal.Height - picBox.Height);
            Height = height < MinimumSize.Height ? MinimumSize.Height : height;
        }
        else
        {
            var height = Height + (picBox.Height - pal.Height);
            Height = height > MaximumSize.Height ? MaximumSize.Height : height;
        }

        if (pal.Width > picBox.Width)
        {
            var width = Width - (pal.Width - picBox.Width);
            Width = width < MinimumSize.Width ? MinimumSize.Width : width;
        }
        else
        {
            var width = Width + (picBox.Width - pal.Width);
            Width = width > MaximumSize.Width ? MaximumSize.Width : width;
        }
    }

    public T GetDataSourceItem<T>() where T : class
    {
        return DataSourceItemObj as T;
    }

    public void AppendTextToTitle(string title)
    {
        if (!string.IsNullOrEmpty(title))
        {
            Text += title;
        }
    }

    public void OpenImageFileDialog()
    {
        using var dlg = new OpenFileDialog();
        dlg.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (dlg.ShowDialog(this) != DialogResult.OK
            || string.IsNullOrEmpty(dlg.FileName)
            || !File.Exists(dlg.FileName))
        {
            return;
        }
        ShowImageByPath(dlg.FileName);
    }

    public DialogResult ShowDialogImage(IWin32Window owner = null)
    {
        if (ImageBytes == null || ImageBytes.Count < 1)
        {
            return DialogResult.Cancel;
        }

        return owner != null ? ShowDialog(owner) : ShowDialog();
    }
}