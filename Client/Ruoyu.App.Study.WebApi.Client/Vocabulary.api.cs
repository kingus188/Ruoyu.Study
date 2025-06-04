using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.App.Study.WebApi.Client;

public static class Vocabulary
{
    public static bool Add(VocabularyDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<VocabularyDto, bool>($"Vocabulary/Add", data);
        return ret.Item2;
    }

    public static bool Update(VocabularyDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<VocabularyDto, bool>($"Vocabulary/Update", data);
        return ret.Item2;
    }

    public static VocabularyDto Get(string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<VocabularyDto>($"Vocabulary/{id}");
        return ret.Item2;
    }

    public static PageResultDto<VocabularyDto> Search(string key, int page = 1, int pageSize = 20)
    {
        var ret = WebApiClient.Instance.GetWithToken<PageResultDto<VocabularyDto>>($"Vocabulary/Search?keyword={key}&page={page}&size={pageSize}");
        return ret.Item2;
    }
}