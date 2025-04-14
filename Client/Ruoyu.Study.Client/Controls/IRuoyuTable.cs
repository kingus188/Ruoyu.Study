using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;

namespace Ruoyu.Study.Client.Controls;

internal interface IRuoyuTable
{
    void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject);
}