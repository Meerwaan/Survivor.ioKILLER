namespace Survivor
{
    /// <summary>
    /// Where a platform's decoded events go: one method per <see cref="LiveEvents"/> entry point. The decoders
    /// (<see cref="TikTokEvents"/>, <see cref="TwitchIrc"/>) only talk to this, so they hold no Unity code, run on the
    /// network threads, and can be tested outside the editor. In the game the sink is <see cref="PostedLiveSink"/>,
    /// which hops to the main thread.
    /// </summary>
    public interface ILiveSink
    {
        void Comment(LiveUserInfo user, string text);
        void Arrive(LiveUserInfo user);
        void Like(LiveUserInfo user, int count);
        /// <summary>One gift or one whole combo, sent once: <paramref name="coinsEach"/> TikTok coins, <paramref name="count"/> times.</summary>
        void Gift(LiveUserInfo user, string giftName, int coinsEach, int count);
        void Follow(LiveUserInfo user);
        void Share(LiveUserInfo user);
        void Subscribe(LiveUserInfo user, int months);
        void Raid(LiveUserInfo user, int viewers);
        void ViewerCount(int count);
        void Connection(string platform, bool connected, string message);
    }
}
