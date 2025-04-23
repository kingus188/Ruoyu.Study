using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Api;

internal class PrintHelper
{
    private const int MarginLeft = 10;
    private const int MarginTop = 20;

    private List<Image> _images;
    private int _currentIndex;
    private float _currentY;

    public void Print(List<string> base64Images)
    {
        // 转换Base64图片
        _images = base64Images.Select(s =>
        {
            var bytes = Convert.FromBase64String(s);
            using var ms = new MemoryStream(bytes);
            return Image.FromStream(ms);
        }).ToList();

        using var printDoc = new PrintDocument();
        printDoc.PrintPage += PrintHandler;

        // 设置纸张类型
        printDoc.DefaultPageSettings.PaperSize = new PaperSize("A4", 210, 297)
        {
            RawKind = (int)PaperKind.A4
        };

        var dialog = new PrintDialog { Document = printDoc };
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            // 可选：添加打印预览
            //var preview = new PrintPreviewDialog { Document = printDoc };
            //if (preview.ShowDialog() == DialogResult.OK)
            //{
            //}

            printDoc.Print();
        }

        // 释放图片资源
        foreach (var img in _images) img.Dispose();
    }

    private void PrintHandler(object sender, PrintPageEventArgs e)
    {
        var settings = e.PageSettings;
        var printableHeight = settings.PrintableArea.Height - MarginTop;

        while (_currentIndex < _images.Count)
        {
            var img = _images[_currentIndex];

            // 换页检查
            if (_currentY + img.Height > printableHeight)
            {
                e.HasMorePages = true;
                _currentY = 0;
                return;
            }

            // 绘制图片（保持原始尺寸）
            e.Graphics?.DrawImage(
                img,
                MarginLeft,
                MarginTop + _currentY,
                img.Width,
                img.Height);

            _currentY += img.Height + 5; // 图片间距
            _currentIndex++;

            // 强制换页检查
            if (!(_currentY > printableHeight)) continue;
            e.HasMorePages = true;
            _currentY = 0;
            return;
        }

        // 打印完成重置状态
        _currentIndex = 0;
        _currentY = 0;
        e.HasMorePages = false;
    }
}