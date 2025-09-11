using Org.BouncyCastle.Bcpg.OpenPgp;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;

namespace Ruoyu.Study.Client.Base;

internal interface IBusinessControl
{
    void Init(string role, StuInfoDto stuInfo, int subject);
}