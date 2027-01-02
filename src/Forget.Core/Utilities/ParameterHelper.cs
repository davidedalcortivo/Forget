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

        public static Array CreateArray(IReadOnlyList<object> values, int start, int end)
        {
            Type valueType = values[start].GetType();
            Type elementType = valueType.IsEnum ? Enum.GetUnderlyingType(valueType) : valueType;

            if (elementType == typeof(byte))
                elementType = typeof(short);

            bool convert = elementType != valueType;
            Array array = Array.CreateInstance(elementType, end - start);

            for (int i = start; i < end; i++)
                array.SetValue(convert ? Convert.ChangeType(values[i], elementType) : values[i], i - start);

            return array;
        }
    }
}
