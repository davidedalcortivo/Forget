using Dapper;
using System.Data;
using System.Globalization;


namespace Forget.Sample
{
    /// <summary>Reads the types that SQLite does not have, such as <see cref="decimal"/> and <see cref="Guid"/>.</summary>
    public sealed class SqliteTypeHandler<T> : SqlMapper.TypeHandler<T> where T : IParsable<T>
    {
        public override void SetValue(IDbDataParameter parameter, T? value)
        {
            parameter.Value = value;
        }

        public override T Parse(object value)
        {
            if (value is string text)
                return T.Parse(text, CultureInfo.InvariantCulture);

            return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
        }
    }
}
