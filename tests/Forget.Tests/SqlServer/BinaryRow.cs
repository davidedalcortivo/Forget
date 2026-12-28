using Forget.Core.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.SqlServer
{
    [Table("BinaryRow", Schema = "dbo")]
    internal sealed class BinaryRow
    {
        [Key]
        public int Id { get; set; }

        public byte[]? Hash { get; set; }
        public byte[]? Data { get; set; }
    }

    [Table("BinaryKeyRow", Schema = "dbo")]
    internal sealed class BinaryKeyRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        public byte[]? Hash { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
