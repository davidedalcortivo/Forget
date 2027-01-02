using Dapper;
using System.Data;
using System.Globalization;


namespace Forget.Tests.Sqlite
{
    /// <summary>The handler of the README, for the types Dapper cannot read from SQLite on its own.</summary>
    internal sealed class SqliteTypeHandler<T> : SqlMapper.TypeHandler<T> where T : IParsable<T>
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
