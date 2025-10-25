public enum ChatEventType
{
    Message = 0,      // Regular chat message
    ChatInvite = 1,   // New chat invitation
    ChatDeclined = 2, // Invitation declined
    ChatLeft = 3,     // User left the chat
    Accepted = 5,     // Invitation accepted
    Cancelled = 6,    // Creator cancelled the invitation
    Error = 7         // Error event
}