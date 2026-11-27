using System;

namespace Survivor
{
    /// <summary>
    /// The game's <see cref="ILiveSink"/>: every call is queued with <see cref="LiveEvents.Post"/> and replayed on the
    /// main thread by LiveMode, in the order it came (so "Subscribe then Gift" stays in that order). Safe from any thread.
    /// Once <see cref="Close"/> is called nothing more is queued: a socket that dies while the scene unloads cannot
    /// push events into the next session.
    /// </summary>
    public sealed class PostedLiveSink : ILiveSink
    {
        volatile bool closed;

        /// <summary>Main thread, just before LiveEvents.SetConnection: lets the adapter keep its Connected flag in step.</summary>
        public Action<string, bool, string> ConnectionChanged;

        public void Close() => closed = true;

        void Post(Action a)
        {
            if (!closed) LiveEvents.Post(a);
        }

        public void Comment(LiveUserInfo user, string text) => Post(() => LiveEvents.Comment(user, text));
        public void Arrive(LiveUserInfo user) => Post(() => LiveEvents.Arrive(user));
        public void Like(LiveUserInfo user, int count) => Post(() => LiveEvents.Like(user, count));
        public void Gift(LiveUserInfo user, string giftName, int coinsEach, int count) => Post(() => LiveEvents.Gift(user, giftName, coinsEach, count));
        public void Follow(LiveUserInfo user) => Post(() => LiveEvents.Follow(user));
        public void Share(LiveUserInfo user) => Post(() => LiveEvents.Share(user));
        public void Subscribe(LiveUserInfo user, int months) => Post(() => LiveEvents.Subscribe(user, months));
        public void Raid(LiveUserInfo user, int viewers) => Post(() => LiveEvents.Raid(user, viewers));
        public void ViewerCount(int count) => Post(() => LiveEvents.SetViewerCount(count));

        public void Connection(string platform, bool connected, string message) => Post(() =>
        {
            ConnectionChanged?.Invoke(platform, connected, message);
            LiveEvents.SetConnection(platform, connected, message);
        });
    }
}
