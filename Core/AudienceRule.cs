namespace AbilitySounds.Core;

public static class AudienceRule
{
    public static bool Allows(bool enableSound, bool inPvp, bool isMe, bool playForMe, bool playForOthers)
        => enableSound && !inPvp && (isMe ? playForMe : playForOthers);
}
