using Dapper;
using Forget.Core.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.PostgreSql
{
    /// <summary>A number whose handler sends whole values and the others with two types that have nothing in common.</summary>
    internal sealed record PostgreSqlNumberOrText(string Value);

    internal sealed class PostgreSqlNumberOrTextHandler : SqlMapper.TypeHandler<PostgreSqlNumberOrText>
    {
        public override void SetValue(IDbDataParameter parameter, PostgreSqlNumberOrText? value)
        {
            bool isNumber = int.TryParse(value?.Value, out int number);
            parameter.DbType = isNumber ? DbType.Int32 : DbType.String;
            parameter.Value = isNumber ? number : (object?)value?.Value ?? DBNull.Value;
        }

        public override PostgreSqlNumberOrText Parse(object value) => new((string)value);
    }

    /// <summary>A text whose handler asks the driver to send three characters at most.</summary>
    internal sealed record PostgreSqlShortText(string Value);

    internal sealed class PostgreSqlShortTextHandler : SqlMapper.TypeHandler<PostgreSqlShortText>
    {
        public override void SetValue(IDbDataParameter parameter, PostgreSqlShortText? value)
        {
            parameter.DbType = DbType.String;
            parameter.Size = 3;
            parameter.Value = (object?)value?.Value ?? DBNull.Value;
        }

        public override PostgreSqlShortText Parse(object value) => new((string)value);
    }

    [Table("ArrayRow", Schema = "dbo")]
    internal sealed class ArrayRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        /// <summary><c>VARCHAR(5) UNIQUE</c>.</summary>
        public string? Code { get; set; }

        /// <summary><c>CHAR(5)</c>.</summary>
        public string? Fixed { get; set; }

        /// <summary>A domain on another domain on <c>VARCHAR(5)</c>.</summary>
        public string? Domain { get; set; }

        /// <summary><c>TEXT</c>.</summary>
        public string? Body { get; set; }

        /// <summary><c>BYTEA</c>.</summary>
        public byte[]? Data { get; set; }

        /// <summary><c>NUMERIC(10,2)</c>.</summary>
        public object? Any { get; set; }

        /// <summary><c>TIMESTAMPTZ</c>.</summary>
        public DateTimeOffset? Moment { get; set; }

        /// <summary><c>TEXT</c>.</summary>
        public PostgreSqlNumberOrText? Handled { get; set; }

        /// <summary><c>TEXT</c>.</summary>
        public PostgreSqlShortText? Short { get; set; }

        /// <summary><c>JSONB</c>.</summary>
        public string? Document { get; set; }

        /// <summary>An enumerated type of the database.</summary>
        public string? Level { get; set; }

        /// <summary><c>UUID</c>.</summary>
        public string? Token { get; set; }
    }

    /// <summary>One column of <see cref="ArrayRow"/>, for the single <c>Insert</c> that sends no text to the others.</summary>
    [Table("ArrayRow", Schema = "dbo")]
    internal sealed class SingleShortRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        public PostgreSqlShortText? Short { get; set; }
    }

    [Table("Widget", Schema = "dbo")]
    internal sealed class LargeRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Nickname { get; set; }
        public int? Quantity { get; set; }
        public bool IsActive { get; set; }
        public decimal Price { get; set; }
    }

    [Table("ListRow", Schema = "dbo")]
    internal sealed class ListRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        /// <summary><c>TEXT[]</c>.</summary>
        public string[]? Tags { get; set; }

        /// <summary><c>INTEGER[]</c>.</summary>
        public int[]? Numbers { get; set; }

        /// <summary><c>VARCHAR(5)[]</c>.</summary>
        public string[]? Codes { get; set; }
    }

    [Table("DecimalKeyRow", Schema = "dbo")]
    internal sealed class DecimalKeyRow
    {
        /// <summary><c>NUMERIC(10,2)</c>.</summary>
        [Key]
        public decimal Code { get; set; }

        public int Value { get; set; }
    }

    [Table("GeneratedRegion", Schema = "dbo")]
    internal sealed class GeneratedRegionRow
    {
        [Key]
        [UpsertKey]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        public string? Region { get; set; }

        public string? Name { get; set; }

        public decimal? Price { get; set; }
    }

    /// <summary>A table whose columns no test reads before the commands.</summary>
    internal sealed class NeverLoadedRow
    {
        public int Id { get; set; }
    }
}
