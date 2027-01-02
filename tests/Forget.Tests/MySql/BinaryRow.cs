using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.MySql
{
    [Table("BinaryRow")]
    internal sealed class BinaryRow
    {
        [Key]
        public int Id { get; set; }

        public byte[]? Hash { get; set; }
        public byte[]? Data { get; set; }
    }
}
