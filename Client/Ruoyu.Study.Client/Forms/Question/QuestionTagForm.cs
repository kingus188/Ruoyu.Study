using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms.Question;

public partial class QuestionTagForm : Form
{
    private readonly QuestionDto _question;
    private readonly int _grade;
    private readonly int _subject;
    private List<KnowledgeDto> _allKnowledge;
    private List<QuestionKnowledgeTag> _currentTags;
    private List<QuestionKnowledgeTag> _originalTags;

    public QuestionTagForm(QuestionDto question, int grade, int subject)
    {
        _question = question ?? throw new ArgumentNullException(nameof(question));
        _grade = grade;
        _subject = subject;
        InitializeComponent();
        InitializeData();
    }

    private void InitializeData()
    {
        try
        {
            // 加载当前年级和学科的知识点
            LoadKnowledgeData();

            // 加载当前题目的知识点标签
            LoadCurrentTags();

            BindData();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }

    /// <summary>
    /// 加载知识点数据
    /// </summary>
    private void LoadKnowledgeData()
    {
        try
        {
            // 使用分页查询获取所有知识点
            var pageResult = Knowledge.GetByGradeAndSubject(_grade.ToString(), _subject.ToString(), 1, 1000);
            _allKnowledge = pageResult?.Items?.ToList() ?? new List<KnowledgeDto>();
            
            // 如果分页查询没有结果，尝试使用Search方法
            if (_allKnowledge.Count == 0)
            {
                var searchResult = Knowledge.Search("");
                _allKnowledge = searchResult?.Where(k => k.Grade == _grade && k.Subject == _subject).ToList() ?? new List<KnowledgeDto>();
            }

            // 如果还是没有结果，显示调试信息
            if (_allKnowledge.Count == 0)
            {
                MessageBox.Show($"未找到年级{_grade}学科{_subject}的知识点数据。请确保已创建相关知识点。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载知识点数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _allKnowledge = new List<KnowledgeDto>();
        }
    }

    /// <summary>
    /// 加载当前题目的标签
    /// </summary>
    private void LoadCurrentTags()
    {
        try
        {
            var currentTags = LibraryApi.GetTags(_grade, _subject, _question.Id);
            _currentTags = currentTags?.Select(t => new QuestionKnowledgeTag 
            { 
                KnowledgeId = t.Id, 
                KnowledgeName = t.Name, 
                Weight = 1.0 
            }).ToList() ?? new List<QuestionKnowledgeTag>();

            _originalTags = _currentTags.Select(t => new QuestionKnowledgeTag 
            { 
                KnowledgeId = t.KnowledgeId, 
                KnowledgeName = t.KnowledgeName, 
                Weight = t.Weight 
            }).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载题目标签时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _currentTags = new List<QuestionKnowledgeTag>();
            _originalTags = new List<QuestionKnowledgeTag>();
        }
    }

    private void BindData()
    {
        // 绑定当前标签到列表
        RefreshTagsList();

        // 绑定知识点到下拉框
        RefreshKnowledgeComboBox(_allKnowledge);
    }

    private void UpdateTagCount()
    {
        lblTagCount.Text = $"当前标签数量: {_currentTags.Count}";
    }

    /// <summary>
    /// 刷新标签列表显示
    /// </summary>
    private void RefreshTagsList()
    {
        // 保存当前选中的项目ID
        string selectedKnowledgeId = null;
        if (listBoxTags.SelectedItem is QuestionKnowledgeTag selectedItem)
        {
            selectedKnowledgeId = selectedItem.KnowledgeId;
        }
        
        // 完全清空ListBox
        listBoxTags.DataSource = null;
        listBoxTags.Items.Clear();
        
        // 手动添加项目，确保正确显示
        foreach (var tag in _currentTags)
        {
            listBoxTags.Items.Add(tag);
        }
        
        // 尝试恢复选中状态
        if (!string.IsNullOrEmpty(selectedKnowledgeId))
        {
            for (int i = 0; i < listBoxTags.Items.Count; i++)
            {
                if (listBoxTags.Items[i] is QuestionKnowledgeTag item && item.KnowledgeId == selectedKnowledgeId)
                {
                    listBoxTags.SelectedIndex = i;
                    break;
                }
            }
        }
        
        UpdateTagCount();
    }

    private void btnAddTag_Click(object sender, EventArgs e)
    {
        if (cmbKnowledge.SelectedItem is KnowledgeDto selectedKnowledge)
        {
            // 检查是否已经存在
            if (_currentTags.Any(t => t.KnowledgeId == selectedKnowledge.Id))
            {
                MessageBox.Show("该知识点已经添加", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 使用简化的权重设置对话框
            var weight = ShowWeightInputDialog(selectedKnowledge.Name);
            if (weight.HasValue)
            {
                var newTag = new QuestionKnowledgeTag
                {
                    KnowledgeId = selectedKnowledge.Id,
                    KnowledgeName = selectedKnowledge.Name,
                    Weight = weight.Value
                };

                _currentTags.Add(newTag);
                RefreshTagsList();
            }
        }
        else
        {
            MessageBox.Show("请选择要添加的知识点", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void btnRemoveTag_Click(object sender, EventArgs e)
    {
        if (listBoxTags.SelectedItem is QuestionKnowledgeTag selectedTag)
        {
            _currentTags.Remove(selectedTag);
            RefreshTagsList();
        }
        else
        {
            MessageBox.Show("请选择要移除的标签", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>
    /// 显示权重输入对话框
    /// </summary>
    private double? ShowWeightInputDialog(string knowledgeName)
    {
        using var inputForm = new Form
        {
            Text = "设置权重",
            Size = new System.Drawing.Size(350, 180),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var label = new Label
        {
            Text = $"为知识点 \"{knowledgeName}\" 设置权重",
            Location = new System.Drawing.Point(15, 20),
            Size = new System.Drawing.Size(320, 20),
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular)
        };

        var labelRange = new Label
        {
            Text = "权重范围: 1.0 - 10.0",
            Location = new System.Drawing.Point(15, 45),
            Size = new System.Drawing.Size(320, 15),
            Font = new System.Drawing.Font("Microsoft YaHei UI", 8F, System.Drawing.FontStyle.Regular),
            ForeColor = System.Drawing.Color.Gray
        };

        var numericUpDown = new NumericUpDown
        {
            DecimalPlaces = 1,
            Minimum = 1.0m,
            Maximum = 10.0m,
            Value = 1.0m,
            Location = new System.Drawing.Point(15, 70),
            Size = new System.Drawing.Size(120, 25),
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular)
        };

        var btnOK = new Button
        {
            Text = "确定",
            DialogResult = DialogResult.OK,
            Location = new System.Drawing.Point(150, 110),
            Size = new System.Drawing.Size(80, 30),
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular)
        };

        var btnCancel = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Location = new System.Drawing.Point(240, 110),
            Size = new System.Drawing.Size(80, 30),
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular)
        };

        inputForm.Controls.AddRange(new Control[] { label, labelRange, numericUpDown, btnOK, btnCancel });
        inputForm.AcceptButton = btnOK;
        inputForm.CancelButton = btnCancel;

        if (inputForm.ShowDialog() == DialogResult.OK)
        {
            return (double)numericUpDown.Value;
        }

        return null;
    }

    private void btnSave_Click(object sender, EventArgs e)
    {
        try
        {
            // 移除所有现有标签
            LibraryApi.RemoveAllTags(_grade, _subject, _question.Id);

            // 添加新的标签
            if (_currentTags.Count > 0)
            {
                var tags = _currentTags.Select(t => new KnowledgeTagDto
                {
                    KnowledgeId = t.KnowledgeId,
                    Weight = t.Weight
                }).ToList();

                LibraryApi.TagKnowledge(_grade, _subject, _question.Id, tags);
            }

            MessageBox.Show("知识点标签保存成功", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"保存标签时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void txtSearch_TextChanged(object sender, EventArgs e)
    {
        var searchText = txtSearch.Text.Trim();
        if (string.IsNullOrEmpty(searchText))
        {
            RefreshKnowledgeComboBox(_allKnowledge);
        }
        else
        {
            var filtered = _allKnowledge.Where(k => k.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase)).ToList();
            RefreshKnowledgeComboBox(filtered);
        }
    }

    /// <summary>
    /// 刷新知识点下拉框
    /// </summary>
    private void RefreshKnowledgeComboBox(List<KnowledgeDto> knowledgeList)
    {
        cmbKnowledge.DataSource = null;
        cmbKnowledge.DisplayMember = "Name";
        cmbKnowledge.ValueMember = "Id";
        cmbKnowledge.DataSource = knowledgeList;
    }

    private void listBoxTags_DoubleClick(object sender, EventArgs e)
    {
        if (listBoxTags.SelectedItem is QuestionKnowledgeTag selectedTag)
        {
            var newWeight = ShowWeightInputDialog(selectedTag.KnowledgeName);
            if (newWeight.HasValue)
            {
                selectedTag.Weight = newWeight.Value;
                RefreshTagsList();
            }
        }
    }
}

