using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SecureChat.NewClient.Services
{
    public class MessageRecord
    {
        public int FromId { get; set; }
        public int ToId { get; set; }
        public int ChatId { get; set; }
        public byte[] Data { get; set; }
        public string? DataType { get; set; }
        public string? FileName { get; set; }
        public DateTime SentAt { get; set; }
    }
}
