using SecureChat.Common.Models;
using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace SecureChat.Client.Services;

internal class ChatInfoResponse
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int State { get; set; }
    public string Algorithm { get; set; }
    public string Padding { get; set; }
    public string ModeCipher { get; set; }
    public DateTime CreatedAt { get; set; }
    public int ParticipantId { get; set; }
    public int CreatorId { get; set; }
}