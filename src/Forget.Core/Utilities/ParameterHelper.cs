using System.Data;


namespace Forget.Core.Utilities
{
    internal static class ParameterHelper
    {
        public static IEnumerable<IGrouping<string, TParameter>> GroupByColumn<TParameter>(IDataParameterCollection parameters) where TParameter : IDbDataParameter
        {
            return parameters.Cast<TParameter>()
                .Where(x => x.Direction == ParameterDirection.Input && x.ParameterName.Contains('_'))
                .GroupBy(x => x.ParameterName[..x.ParameterName.LastIndexOf('_')]);
        }

        public static bool IsNull(IDbDataParameter parameter)
        {
            return parameter.Value is null or DBNull;
        }
    }
}
