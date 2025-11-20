using System;
using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Test.Controls;

namespace Ruoyu.Study.Vocabulary.Test.Forms
{
    public partial class VocabularyBookResultForm : Form
    {
        private VocabularyBookListControl _listControl;
        private VocabularyBookDetailControl _detailControl;
        
        public VocabularyBookResultForm()
        {
            InitializeComponent();
            InitializeControls();
        }
        
        private void InitializeControls()
        {
            // 初始化列表控件
            _listControl = new VocabularyBookListControl();
            _listControl.Dock = DockStyle.Fill;
            
            // 初始化详情控件
            _detailControl = new VocabularyBookDetailControl();
            _detailControl.Dock = DockStyle.Fill;
            _detailControl.Visible = false;
            
            // 添加到窗体
            Controls.Add(_detailControl);
            Controls.Add(_listControl);
        }
        
        public void ShowBookList(VocabularyBookPageResult result)
        {
            _listControl.SetDataSource(result);
            _listControl.Visible = true;
            _detailControl.Visible = false;
            
            Text = $"单词本列表 (共{result.TotalCount}条记录)";
            
            // 设置窗体大小
            Width = 800;
            Height = 600;
            
            ShowDialog();
        }
        
        public void ShowBookList(VocabularyBookDtoList result)
        {
            // 将VocabularyBookDtoList转换为VocabularyBookPageResult
            var pageResult = new VocabularyBookPageResult
            {
                Items = { result.Books },
                TotalCount = result.Books.Count,
                TotalPage = 1
            };
            
            ShowBookList(pageResult);
        }
        
        public void ShowBookDetail(VocabularyBookDto book)
        {
            _detailControl.SetBookData(book);
            _detailControl.Visible = true;
            _listControl.Visible = false;
            
            Text = $"单词本详情 - {book.BookName}";
            
            // 设置窗体大小
            Width = 600;
            Height = 400;
            
            ShowDialog();
        }
        
        private void InitializeComponent()
        {
            SuspendLayout();
            
            // VocabularyBookResultForm
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(800, 600);
            Name = "VocabularyBookResultForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "单词本查询结果";
            
            ResumeLayout(false);
        }
    }
}