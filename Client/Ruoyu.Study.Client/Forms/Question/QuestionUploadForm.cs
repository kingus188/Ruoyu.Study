using Ruoyu.Study.Client.Base;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms.Question;

public partial class QuestionUploadForm : ImageFormBase
{
    public QuestionUploadForm()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 获取题目内容文本
    /// </summary>
    public string Content => txt_Content.Text.Trim();

    protected override void SetMinSize()
    {
        base.SetMinSize();
        MinimumSize = new System.Drawing.Size(300, 210);
    }

    private void btn_Select_Click(object sender, System.EventArgs e)
    {
        if(OpenImageFileDialog())
        {
            txt_Content.Dock = DockStyle.Bottom;
            txt_Content.Height = 50;
            pal_Content.Dock = DockStyle.Fill;
            picBox.Dock = DockStyle.Fill;
        }
        else
        {
            picBox.Dock = DockStyle.None;
            pal_Content.Dock= DockStyle.None;
            pal_Content.Visible = false;
            txt_Content.Dock = DockStyle.Fill;
        }
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {
        if (ImageBytes == null
            || ImageBytes.Count < 1
            || string.IsNullOrEmpty(txt_Content.Text))
        {
            MessageBox.Show(@"请选择图片或填写文字题干");
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
