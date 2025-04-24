using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;

namespace Ruoyu.Study.Client.Base;

internal interface IBusinessControl
{
    void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject);
}