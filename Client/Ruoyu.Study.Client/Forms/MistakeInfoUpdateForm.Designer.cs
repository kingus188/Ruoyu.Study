using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

partial class MistakeInfoUpdateForm
{
    private IContainer components = null;
    private ComboBox comboSubject;
    private ComboBox comboGrade;
    private TextBox txtComments;
    private Button btnOK;
    private Button btnCancel;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.components = new System.ComponentModel.Container();
        this.comboSubject = new System.Windows.Forms.ComboBox();
        this.comboGrade = new System.Windows.Forms.ComboBox();
        this.txtComments = new System.Windows.Forms.TextBox();
        this.btnOK = new System.Windows.Forms.Button();
        this.btnCancel = new System.Windows.Forms.Button();
        this.mainContainer = new System.Windows.Forms.TableLayoutPanel();
        this.formPanel = new System.Windows.Forms.TableLayoutPanel();
        this.labelSubject = new System.Windows.Forms.Label();
        this.labelGrade = new System.Windows.Forms.Label();
        this.labelComments = new System.Windows.Forms.Label();
        this.buttonPanel = new System.Windows.Forms.FlowLayoutPanel();
        this.mainContainer.SuspendLayout();
        this.formPanel.SuspendLayout();
        this.buttonPanel.SuspendLayout();
        this.SuspendLayout();
        // 
        // comboSubject
        // 
        this.comboSubject.Dock = System.Windows.Forms.DockStyle.Fill;
        this.comboSubject.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.comboSubject.FormattingEnabled = true;
        this.comboSubject.Location = new System.Drawing.Point(96, 3);
        this.comboSubject.Name = "comboSubject";
        this.comboSubject.Size = new System.Drawing.Size(309, 23);
        this.comboSubject.TabIndex = 0;
        // 
        // comboGrade
        // 
        this.comboGrade.Dock = System.Windows.Forms.DockStyle.Fill;
        this.comboGrade.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.comboGrade.FormattingEnabled = true;
        this.comboGrade.Location = new System.Drawing.Point(96, 32);
        this.comboGrade.Name = "comboGrade";
        this.comboGrade.Size = new System.Drawing.Size(309, 23);
        this.comboGrade.TabIndex = 1;
        // 
        // txtComments
        // 
        this.txtComments.Dock = System.Windows.Forms.DockStyle.Fill;
        this.txtComments.Location = new System.Drawing.Point(96, 61);
        this.txtComments.Multiline = true;
        this.txtComments.Name = "txtComments";
        this.txtComments.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
        this.txtComments.Size = new System.Drawing.Size(309, 66);
        this.txtComments.TabIndex = 2;
        // 
        // btnOK
        // 
        this.btnOK.Location = new System.Drawing.Point(246, 3);
        this.btnOK.Name = "btnOK";
        this.btnOK.Size = new System.Drawing.Size(75, 27);
        this.btnOK.TabIndex = 3;
        this.btnOK.Text = "确定";
        this.btnOK.UseVisualStyleBackColor = true;
        this.btnOK.Click += new System.EventHandler(this.OnOkClick);
        // 
        // btnCancel
        // 
        this.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
        this.btnCancel.Location = new System.Drawing.Point(327, 3);
        this.btnCancel.Name = "btnCancel";
        this.btnCancel.Size = new System.Drawing.Size(75, 27);
        this.btnCancel.TabIndex = 4;
        this.btnCancel.Text = "取消";
        this.btnCancel.UseVisualStyleBackColor = true;
        // 
        // mainContainer
        // 
        this.mainContainer.ColumnCount = 1;
        this.mainContainer.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
        this.mainContainer.Controls.Add(this.formPanel, 0, 0);
        this.mainContainer.Controls.Add(this.buttonPanel, 0, 1);
        this.mainContainer.Dock = System.Windows.Forms.DockStyle.Fill;
        this.mainContainer.Location = new System.Drawing.Point(0, 0);
        this.mainContainer.Name = "mainContainer";
        this.mainContainer.Padding = new System.Windows.Forms.Padding(12);
        this.mainContainer.RowCount = 2;
        this.mainContainer.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
        this.mainContainer.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 40F));
        this.mainContainer.Size = new System.Drawing.Size(420, 220); // 缩小窗体宽度和高度
        this.mainContainer.TabIndex = 5;
        // 
        // formPanel
        // 
        this.formPanel.ColumnCount = 2;
        this.formPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F)); // 标签占 20%
        this.formPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 80F)); // 控件占 80%
        this.formPanel.Controls.Add(this.labelSubject, 0, 0);
        this.formPanel.Controls.Add(this.comboSubject, 1, 0);
        this.formPanel.Controls.Add(this.labelGrade, 0, 1);
        this.formPanel.Controls.Add(this.comboGrade, 1, 1);
        this.formPanel.Controls.Add(this.labelComments, 0, 2);
        this.formPanel.Controls.Add(this.txtComments, 1, 2);
        this.formPanel.Dock = System.Windows.Forms.DockStyle.Fill;
        this.formPanel.Location = new System.Drawing.Point(15, 15);
        this.formPanel.Name = "formPanel";
        this.formPanel.RowCount = 3;
        this.formPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
        this.formPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
        this.formPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
        this.formPanel.Size = new System.Drawing.Size(390, 130); // 调整内部面板大小
        this.formPanel.TabIndex = 0;
        // 
        // labelSubject
        // 
        this.labelSubject.AutoSize = true;
        this.labelSubject.Dock = System.Windows.Forms.DockStyle.Fill;
        this.labelSubject.Location = new System.Drawing.Point(3, 0);
        this.labelSubject.Name = "labelSubject";
        this.labelSubject.Size = new System.Drawing.Size(72, 29);
        this.labelSubject.TabIndex = 3;
        this.labelSubject.Text = "科目：";
        this.labelSubject.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        // 
        // labelGrade
        // 
        this.labelGrade.AutoSize = true;
        this.labelGrade.Dock = System.Windows.Forms.DockStyle.Fill;
        this.labelGrade.Location = new System.Drawing.Point(3, 29);
        this.labelGrade.Name = "labelGrade";
        this.labelGrade.Size = new System.Drawing.Size(72, 29);
        this.labelGrade.TabIndex = 4;
        this.labelGrade.Text = "年级：";
        this.labelGrade.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        // 
        // labelComments
        // 
        this.labelComments.AutoSize = true;
        this.labelComments.Dock = System.Windows.Forms.DockStyle.Fill;
        this.labelComments.Location = new System.Drawing.Point(3, 58);
        this.labelComments.Name = "labelComments";
        this.labelComments.Size = new System.Drawing.Size(72, 72);
        this.labelComments.TabIndex = 5;
        this.labelComments.Text = "备注：";
        this.labelComments.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        // 
        // buttonPanel
        // 
        this.buttonPanel.Controls.Add(this.btnOK);
        this.buttonPanel.Controls.Add(this.btnCancel);
        this.buttonPanel.Dock = System.Windows.Forms.DockStyle.Fill;
        this.buttonPanel.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
        this.buttonPanel.Location = new System.Drawing.Point(15, 151);
        this.buttonPanel.Name = "buttonPanel";
        this.buttonPanel.Size = new System.Drawing.Size(390, 34);
        this.buttonPanel.TabIndex = 1;
        // 
        // MistakeInfoUpdateForm
        // 
        this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        this.ClientSize = new System.Drawing.Size(420, 220); // 固定窗体大小
        this.Controls.Add(this.mainContainer);
        this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog; // 禁止调整大小
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.Name = "MistakeInfoUpdateForm";
        this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
        this.Text = "编辑错题信息";
        this.mainContainer.ResumeLayout(false);
        this.formPanel.ResumeLayout(false);
        this.formPanel.PerformLayout();
        this.buttonPanel.ResumeLayout(false);
        this.ResumeLayout(false);
    }

    private TableLayoutPanel mainContainer;
    private TableLayoutPanel formPanel;
    private Label labelSubject;
    private Label labelGrade;
    private Label labelComments;
    private FlowLayoutPanel buttonPanel;
}