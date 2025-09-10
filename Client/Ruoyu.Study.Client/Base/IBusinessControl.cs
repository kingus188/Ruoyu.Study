using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;

namespace Ruoyu.Study.Client.Base;

internal interface IBusinessControl
{
    void Init(UserStatus userStatus, StuInfoDto stuInfo, int subject);
}