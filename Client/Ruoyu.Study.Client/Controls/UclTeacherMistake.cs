using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Forms;

namespace Ruoyu.Study.Client.Controls
{
    public partial class UclTeacherMistake : UserControl, IBusinessControl
    {
        // ReSharper disable once NotAccessedField.Local
        private LoginStatus _loginStatus;
        private StuInfoDto _stuInfo;
        private int _subject;

        private readonly List<MistakeDto> _mistakes = [];
        private const string SelectedButtonText = "已选";

        private readonly Dictionary<string, MistakeDto> _selectedMistake = new Dictionary<string, MistakeDto>();

        public UclTeacherMistake()
        {
            InitializeComponent();
            this.btn_Selected.Text = SelectedButtonText;
        }

        public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
        {
            _loginStatus = loginStatus;
            _stuInfo = stuInfo;
            _subject = subject;

            this.btn_More.Enabled = false;
            this.btn_Selected.Enabled = false;
            try
            {
                _mistakes.Clear();
                this.dataGridView.DataSource = null;
                GetMoreData();
            }
            finally
            {
                this.btn_More.Enabled = true;
                this.btn_Selected.Enabled = true;
            }
        }

        private List<MistakeDto> GetMoreData()
        {
            var data = WebApiClient.Instance.MistakeQuery(_stuInfo.Id, new QueryMistakeDto
            {
                Archived = true,
                TackCount = 5,
                SubjectId = _subject,
                Before = _mistakes.LastOrDefault()?.Date ?? DateTime.Now
            });

            if (data is { Count: > 0 })
            {
                _mistakes.AddRange(data);
                this.dataGridView.DataSource = null;
                this.dataGridView.DataSource = _mistakes;
            }

            return data;
        }

        private void UpdateSelectedButtonText()
        {
            if (_selectedMistake.Count > 0)
            {
                this.btn_Selected.Text = $@"{SelectedButtonText}({_selectedMistake.Count})";
            }
            else
            {
                this.btn_Selected.Text = SelectedButtonText;
            }
        }

        private void btn_More_Click(object sender, EventArgs e)
        {
            var data = GetMoreData();
            if (data == null || data.Count < 1)
            {
                MessageBox.Show(@"无更多数据");
            }
        }

        private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (this.dataGridView.SelectedRows.Count <= 0)
            {
                return;
            }

            if (this.dataGridView.SelectedRows[0].DataBoundItem is not MistakeDto selected)
            {
                return;
            }

            var mistake = WebApiClient.Instance.MistakeDetail(selected.Id, _stuInfo.Id, true);
            using var form = new ImageForm();
            form.ButtonSelectVisible = false;
            form.ButtonWrongVisible = false;
            form.ButtonOkText = "重做";
            form.Text = $@"{_stuInfo.Name} {mistake.Date}";
            form.ShowImage(mistake.ImageData);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                _selectedMistake.TryAdd(mistake.Id, mistake);
            }
            UpdateSelectedButtonText();
        }

        private void btn_Selected_Click(object sender, EventArgs e)
        {
            if (_selectedMistake.Count <= 0) return;

            using var form = new MistakeToTaskForm();
            form.Init(this._selectedMistake, _stuInfo);
            form.ShowDialog(this);
            UpdateSelectedButtonText();
        }
    }
}
