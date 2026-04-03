using System.Collections.Generic;
using Mapster;

namespace Ruoyu.Study.Library.Service.Mapping;

public static class MappingExtensions
{
    public static TDestination MapTo<TDestination>(this object source)
    {
        return source.Adapt<TDestination>();
    }

    public static List<TDestination> MapToList<TDestination>(this IEnumerable<object> source)
    {
        return source.Adapt<List<TDestination>>();
    }
}
