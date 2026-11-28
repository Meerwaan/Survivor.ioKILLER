using System;

namespace Survivor
{
    /// <summary>
    /// The game's <see cref="ILiveSink"/>: every call is queued with <see cref="LiveEvents.Post"/> and replayed on the
    /// main thread by LiveMode, in the order it came (so "Subscribe then Gift" stays in that order). Safe from any thread.
    /// Once <see cref="Close"/> is called nothing more is queued: a socket that dies while the scene unloads cannot
    /// push events into the next session.
    ///
    /// Names are moderated here, at the source (<see cref="ChatFilter.Name"/>, on the main thread): what a real viewer
    /// calls themselves reaches the game already safe to show (no rich-text tags, no emoji boxes, an insult masked,
    /// 24 characters at most), so a screen that forgets to filter, or cuts a name before filtering it, cannot leak it.
    /// ChatFilter.Name gives the same text back for a name it already cleaned, so the HUD's own filtering still works.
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

        /// <summary>Main thread only (ChatFilter's buffers): the viewer with a name the stream may show.</summary>
        static LiveUserInfo Safe(LiveUserInfo user)
        {
            if (!string.IsNullOrEmpty(user.name)) user.name = ChatFilter.Name(user.name);
            return user;
        }

        public void Comment(LiveUserInfo user, string text) => Post(() => LiveEvents.Comment(Safe(user), text));
        public void Arrive(LiveUserInfo user) => Post(() => LiveEvents.Arrive(Safe(user)));
        public void Like(LiveUserInfo user, int count) => Post(() => LiveEvents.Like(Safe(user), count));
        public void Gift(LiveUserInfo user, string giftName, int coinsEach, int count) => Post(() => LiveEvents.Gift(Safe(user), giftName, coinsEach, count));
        public void Follow(LiveUserInfo user) => Post(() => LiveEvents.Follow(Safe(user)));
        public void Share(LiveUserInfo user) => Post(() => LiveEvents.Share(Safe(user)));
        public void Subscribe(LiveUserInfo user, int months) => Post(() => LiveEvents.Subscribe(Safe(user), months));
        public void Raid(LiveUserInfo user, int viewers) => Post(() => LiveEvents.Raid(Safe(user), viewers));
        public void ViewerCount(int count) => Post(() => LiveEvents.SetViewerCount(count));

        public void Connection(string platform, bool connected, string message) => Post(() =>
        {
            ConnectionChanged?.Invoke(platform, connected, message);
            LiveEvents.SetConnection(platform, connected, message);
        });
    }
}
