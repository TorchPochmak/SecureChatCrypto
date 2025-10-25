using SecureChat.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SecureChat.NewClient.Services
{
    public class ChatInfoRecord
    {
        public int ChatId { get; set; }
        public string Algorithm { get; set; }
        public string PaddingMode { get; set; }
        public string CipherMode { get; set; }
        public string PrivateKey { get; set; }
        public string ChatName { get; set; }
        public string PublicKey { get; set; }
        public int CreatorId { get; set; }
        public ChatState State { get; set; }
    }
}
