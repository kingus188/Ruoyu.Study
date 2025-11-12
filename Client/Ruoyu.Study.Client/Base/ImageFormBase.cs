using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Base;

public class ImageFormBase : Form
{
    #region Fields
    private readonly Size _autoMaxSize = new(2048, 1152);

    private Panel _contentPanel;
    private PictureBox _pictureBox;
    private ContextMenuStrip _contextMenuStrip;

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
            _pictureBox = picBox;
            InitializeContextMenu();
            return picBox;
        }

        throw new EntryPointNotFoundException();
    }

    private void InitializeContextMenu()
    {
        if (_pictureBox == null) return;
        
        // 创建新的上下文菜单
        _contextMenuStrip = new ContextMenuStrip();
        var saveMenuItem = new ToolStripMenuItem("保存图片(Save Image)", null, SaveImageMenuItem_Click);
        _contextMenuStrip.Items.Add(saveMenuItem);
        
        // 显式设置右键菜单
        _pictureBox.ContextMenuStrip = _contextMenuStrip;
        
        // 移除之前可能存在的事件处理器，避免重复绑定
        _pictureBox.MouseDown -= PictureBox_MouseDown;
        // 添加右键点击事件
        _pictureBox.MouseDown += PictureBox_MouseDown;
        
        // 确保图片框允许右键操作
        _pictureBox.Enabled = true;
    }
    
    private void PictureBox_MouseDown(object sender, MouseEventArgs e)
    {        if (e.Button == MouseButtons.Right)
        {            // 直接显示上下文菜单
            _contextMenuStrip.Show(_pictureBox, e.Location);
        }
    }

    private void SaveImageMenuItem_Click(object sender, EventArgs e)
    {
        SaveImageToFile();
    }

    private void SaveImageToFile()
    {
        if (_imageBytes == null || _imageBytes.Length == 0)
        {
            MessageBox.Show("没有可保存的图片");
            return;
        }

        using var saveFileDialog = new SaveFileDialog();
        saveFileDialog.Filter = "JPEG图片(*.jpg)|*.jpg|PNG图片(*.png)|*.png|BMP图片(*.bmp)|*.bmp|所有文件(*.*)|*.*";
        saveFileDialog.DefaultExt = ".jpg";
        saveFileDialog.AddExtension = true;
        
        // 设置默认文件名
        string defaultFileName = "错题图片";
        if (DataSourceItemObj is {}) 
        {
            var typeName = DataSourceItemObj.GetType().Name;
            if (typeName.Contains("Mistake"))
            {
                defaultFileName = "错题";
            }
            else if (typeName.Contains("Question"))
            {
                defaultFileName = "题目";
            }
        }
        saveFileDialog.FileName = defaultFileName;
        
        if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                File.WriteAllBytes(saveFileDialog.FileName, _imageBytes);
                MessageBox.Show($"图片已成功保存到:\n{saveFileDialog.FileName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"保存图片失败:\n{ex.Message}");
            }
        }
    }

    protected virtual void SetMinSize()
    {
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
        SetMinSize();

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

        // 确保图片框允许右键菜单，并在ShowImage方法中显式设置
        picBox.ContextMenuStrip = null;
        InitializeContextMenu();
        
        // 确保图片框的AllowDrop属性不会干扰右键操作
        picBox.AllowDrop = false;
        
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
            Height = height > _autoMaxSize.Height ? _autoMaxSize.Height : height;
        }

        if (pal.Width > picBox.Width)
        {
            var width = Width - (pal.Width - picBox.Width);
            Width = width < MinimumSize.Width ? MinimumSize.Width : width;
        }
        else
        {
            var width = Width + (picBox.Width - pal.Width);
            Width = width > _autoMaxSize.Width ? _autoMaxSize.Width : width;
        }
    }

    public T GetDataSourceItem<T>() where T : class
    {
        return DataSourceItemObj as T;
    }

    public bool OpenImageFileDialog()
    {
        using var dlg = new OpenFileDialog();
        dlg.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (dlg.ShowDialog(this) != DialogResult.OK
            || string.IsNullOrEmpty(dlg.FileName)
            || !File.Exists(dlg.FileName))
        {
            return false;
        }

        ShowImageByPath(dlg.FileName);
        return ImageBytes.Count > 0;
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