using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SecureChat.Broker
{
    public static class KafkaConfig
    {
        public static string BootStrapServers { get; } = "kafka:9092";
        public static string ConsumerGroup { get; } = "consumer_group";
    }
}
