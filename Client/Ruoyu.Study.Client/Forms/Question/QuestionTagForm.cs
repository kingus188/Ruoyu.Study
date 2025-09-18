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
            _allKnowledge = Knowledge.Search("").Where(k => k.Grade == _grade && k.Subject == _subject).ToList();
            if (_allKnowledge == null) _allKnowledge = new List<KnowledgeDto>();

            // 加载当前题目的知识点标签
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

            BindData();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }

    private void BindData()
    {
        // 绑定当前标签到列表
        listBoxTags.DisplayMember = "DisplayText";
        listBoxTags.ValueMember = "KnowledgeId";
        listBoxTags.DataSource = _currentTags;

        // 绑定知识点到下拉框
        cmbKnowledge.DisplayMember = "Name";
        cmbKnowledge.ValueMember = "Id";
        cmbKnowledge.DataSource = _allKnowledge;

        UpdateTagCount();
    }

    private void UpdateTagCount()
    {
        lblTagCount.Text = $"当前标签数量: {_currentTags.Count}";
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

            var newTag = new QuestionKnowledgeTag
            {
                KnowledgeId = selectedKnowledge.Id,
                KnowledgeName = selectedKnowledge.Name,
                Weight = 1.0
            };

            _currentTags.Add(newTag);
            listBoxTags.DataSource = null;
            listBoxTags.DataSource = _currentTags;
            UpdateTagCount();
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
            listBoxTags.DataSource = null;
            listBoxTags.DataSource = _currentTags;
            UpdateTagCount();
        }
        else
        {
            MessageBox.Show("请选择要移除的标签", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void btnEditWeight_Click(object sender, EventArgs e)
    {
        if (listBoxTags.SelectedItem is QuestionKnowledgeTag selectedTag)
        {
            using var form = new WeightEditForm(selectedTag);
            if (form.ShowDialog() == DialogResult.OK)
            {
                selectedTag.Weight = form.Weight;
                listBoxTags.DataSource = null;
                listBoxTags.DataSource = _currentTags;
            }
        }
        else
        {
            MessageBox.Show("请选择要编辑权重的标签", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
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
            cmbKnowledge.DataSource = _allKnowledge;
        }
        else
        {
            var filtered = _allKnowledge.Where(k => k.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase)).ToList();
            cmbKnowledge.DataSource = filtered;
        }
    }

    private void listBoxTags_DoubleClick(object sender, EventArgs e)
    {
        btnEditWeight_Click(sender, e);
    }
}

/// <summary>
/// 题目知识点标签内部类
/// </summary>
public class QuestionKnowledgeTag
{
    public string KnowledgeId { get; set; }
    public string KnowledgeName { get; set; }
    public double Weight { get; set; }
    
    public string DisplayText => $"{KnowledgeName} (权重: {Weight:F1})";
}
