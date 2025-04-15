using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Forms;

namespace Ruoyu.Study.Client.Controls
{
    public partial class UclTeacherMistake : UserControl, IRuoyuTable
    {
        private LoginStatus _loginStatus;
        private StuInfoDto _stuInfo;
        private int _subject;
        private readonly List<MistakeDto> _mistakes = [];

        public UclTeacherMistake()
        {
            InitializeComponent();
        }

        private void btn_More_Click(object sender, EventArgs e)
        {
            var data = GetMoreData();
            if (data == null || data.Count < 1)
            {
                MessageBox.Show("无更多数据");
            }
        }

        public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
        {
            _loginStatus = loginStatus;
            _stuInfo = stuInfo;
            _subject = subject;
            _mistakes.Clear();
            this.dataGridView.DataSource = null;

            GetMoreData();
        }

        private List<MistakeDto> GetMoreData()
        {
            var data = WebApiClient.Instance.QueryMistake(_stuInfo.Id, new QueryMistakeDto
            {
                Archived = true,
                TackCount = 10,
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

        private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if(this.dataGridView.SelectedRows.Count <= 0)
            {
                return;
            }

            if (this.dataGridView.SelectedRows[0].DataBoundItem is not MistakeDto selected)
            {
                return;
            }

            var mistake = WebApiClient.Instance.MistakeDetail(selected.Id, _stuInfo.Id, true);
            var imgForm = new ImageForm();
            imgForm.ShowImage(mistake.ImageData);
            if(imgForm.ShowDialog(this) == DialogResult.OK)
            {

            }
        }
    }
}
