using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.App.Study.WebApi.Client;

public static class Knowledge
{
    public static bool Add(AddKnowledgeDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<AddKnowledgeDto, bool>($"Knowledge/Add", data);
        return ret.Data;
    }

    public static bool Update(KnowledgeDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<AddKnowledgeDto, bool>($"Knowledge/Update", data);
        return ret.Data;
    }

    public static KnowledgeDto Get(string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<KnowledgeDto>($"Knowledge/{id}");
        return ret.Data;
    }

    public static List<KnowledgeDto> Search(string name)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<KnowledgeDto>>($"Knowledge?name={name}");
        return ret.Data;
    }

    public static List<KnowledgeDto> Sub(string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<KnowledgeDto>>($"Knowledge/sub/{id}");
        return ret.Data;
    }
}