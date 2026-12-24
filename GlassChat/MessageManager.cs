using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using GlassChat.Code;
using GlassChat.Resources;
using GlassChat.Util;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Hooking;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Text.Expressions;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace GlassChat;

public class MessageManager : IAsyncDisposable
{
    public const int MessageDisplayLimit = 10_000;

    private Plugin Plugin { get; }
    public MessageStore Store { get; }

    private Dictionary<ChatType, NameFormatting> Formats { get; } = [];
    private readonly object SessionLock = new();
    private int Session;
    private bool BetweenCharacters;
    private bool WaitingForReceiver;
    private int FilterVersion;
    private ulong LastContentId { get; set; }

    // Messages go into the PendingSync queue first, which will be consumed one
    // at a time in the main thread. This is to delay the async processing until
    // after we've received the content ID from the ContentIdResolver hook.
    //
    // After that, the message is enqueued in the PendingAsync queue, which will
    // be consumed in a separate thread and perform more processing (emotes,
    // URLs) as well as inserting the message into the database.
    private Queue<PendingMessage> PendingSync { get; } = [];
    private readonly BlockingCollection<PendingMessage> PendingAsync = new();
    private readonly Thread PendingMessageThread;

    private Hook<RaptureLogModule.Delegates.AddMsgSourceEntry>? ContentIdResolverHook { get; init; }

    public ulong CurrentContentId
    {
        get
        {
            if (BetweenCharacters)
                return 0;
            var contentId = Plugin.PlayerState.ContentId;
            return contentId == 0 ? LastContentId : contentId;
        }
    }

    public unsafe MessageManager(Plugin plugin)
    {
        Plugin = plugin;

        Store = new MessageStore(DatabasePath(), Dalamud.Utility.Util.IsWine());
        PendingMessageThread = new Thread(ProcessPendingMessages);
        try
        {
            ContentIdResolverHook = Plugin.GameInteropProvider.HookFromAddress<RaptureLogModule.Delegates.AddMsgSourceEntry>(RaptureLogModule.MemberFunctionPointers.AddMsgSourceEntry, ContentIdResolver);
            ContentIdResolverHook.Enable();
            Plugin.ChatGui.ChatMessageUnhandled += ChatMessage;
            Plugin.Framework.Update += OnFrameworkUpdate;
            Plugin.ClientState.Login += Login;
            Plugin.ClientState.Logout += Logout;
            PendingMessageThread.Start();
        }
        catch
        {
            Unsubscribe();
            PendingAsync.Dispose();
            Store.Dispose();
            throw;
        }
    }

    private void Unsubscribe()
    {
        Plugin.ClientState.Login -= Login;
        Plugin.ClientState.Logout -= Logout;
        Plugin.Framework.Update -= OnFrameworkUpdate;
        Plugin.ChatGui.ChatMessageUnhandled -= ChatMessage;
        ContentIdResolverHook?.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        Unsubscribe();
        FlushPending();
        // Wake an idle worker and drain all queued writes before closing SQLite.
        PendingAsync.CompleteAdding();
        PendingMessageThread.Join();
        PendingAsync.Dispose();
        Store.Dispose();
        return ValueTask.CompletedTask;
    }

    public static string DatabasePath()
    {
        return Path.Join(Plugin.Interface.ConfigDirectory.FullName, "chat-sqlite.db");
    }

    private void Login()
    {
        FlushPending();
        BetweenCharacters = false;
        LastContentId = Plugin.PlayerState.ContentId;
    }

    private void Logout(int _, int __)
    {
        // Finish persisting the old character's messages without displaying them
        // in the next session, even if the database worker is still catching up.
        lock (SessionLock)
        {
            FlushPending();
            Session++;
            BetweenCharacters = true;
            WaitingForReceiver = false;
            LastContentId = 0;
            LastMessage = default;
            ClearAllTabs();
            foreach (var tab in Plugin.Config.Tabs)
            {
                tab.Unread = 0;
                tab.CurrentChannel = new UsedChannel();
            }
            Plugin.ServerCore.ClearSession();
        }
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        var contentId = CurrentContentId;
        if (contentId != 0)
        {
            LastContentId = contentId;
            if (WaitingForReceiver)
                FilterAllTabsAsync();
        }

        FlushPending();
    }

    private void FlushPending()
    {
        while (PendingSync.TryDequeue(out var pending))
        {
            if (pending.Receiver == 0 && pending.Session == Session)
                pending.Receiver = LastContentId;
            PendingAsync.Add(pending);
        }
    }

    private void ProcessPendingMessages()
    {
        foreach (var pending in PendingAsync.GetConsumingEnumerable())
        {
            try
            {
                ProcessMessage(pending);
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Error processing pending message");
            }
        }
    }

    public void ClearAllTabs()
    {
        lock (SessionLock)
        {
            Interlocked.Increment(ref FilterVersion);
            foreach (var tab in Plugin.Config.Tabs)
                tab.Clear();
        }
    }

    public void ApplySettings(Configuration settings, bool layoutChanged)
    {
        lock (SessionLock)
        {
            var reload = Plugin.Config.ApplySettings(settings, layoutChanged);
            if (reload.Count != 0)
                FilterTabsAsync(reload);
        }
    }

    private void FilterTabs(List<Tab> tabs, ulong receiver, int version, CancellationToken token)
    {
        DateTimeOffset? since = null;
        if (!Plugin.Config.FilterIncludePreviousSessions)
            since = Plugin.GameStarted;

        using var messages = Store.GetMostRecentMessages(receiver, since);

        // We store the pending messages to be added to the chat log in a
        // temporary list, and apply them all at once after filtering.
        var pendingTabs = tabs.Select(tab => (tab, new List<Message>())).ToList();
        foreach (var message in messages)
        {
            if (token.IsCancellationRequested || version != Volatile.Read(ref FilterVersion))
                return;
            foreach (var (tab, matches) in pendingTabs)
                if (tab.Matches(message))
                    matches.Add(message);
        }

        lock (SessionLock)
        {
            if (token.IsCancellationRequested || version != FilterVersion)
                return;
            foreach (var (tab, pendingMessages) in pendingTabs)
            {
                // A subsequent settings save can replace just this tab's history.
                if (Plugin.Config.Tabs.Any(current => current.Messages == tab.Messages))
                    tab.Messages.AddSortPrune(pendingMessages, MessageDisplayLimit);
            }
        }

        if (!messages.DidError) return;

        WrapperUtil.AddNotification(Language.LoadMessages_Error, NotificationType.Error);

        // Mark the failed messages as deleted so we don't try to load them
        // again.
        var failedIds = messages.FailedMessageIds();
        Plugin.Log.Info($"Marking {failedIds.Count} messages as deleted due to parse failures");
        foreach (var msgId in failedIds)
        {
            if (token.IsCancellationRequested || version != Volatile.Read(ref FilterVersion))
                return;
            Plugin.Log.Debug($"Marking message '{msgId}' as deleted due to parse failure");
            Store.DeleteMessage(msgId);
        }
    }

    public void FilterAllTabsAsync()
    {
        Interlocked.Increment(ref FilterVersion);
        FilterTabsAsync(Plugin.Config.Tabs.ToList());
    }

    // Capture the destination tabs before scheduling. Partial reloads must not
    // cancel history still loading into other tabs. Replaced lists are detached.
    private void FilterTabsAsync(List<Tab> tabs)
    {
        var receiver = CurrentContentId;
        WaitingForReceiver = receiver == 0;
        if (WaitingForReceiver)
            return;

        var version = Volatile.Read(ref FilterVersion);
        Plugin.Work.Run(token =>
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                FilterTabs(tabs, receiver, version, token);
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Error in FilterTabs");
            }

            Plugin.Log.Debug($"FilterTabs took {stopwatch.ElapsedMilliseconds}ms");
        });
    }

    public (SeString? Sender, SeString? Message) LastMessage = (null, null);
    private void ChatMessage(IChatMessage message)
    {
        LastMessage = (message.Sender, message.Message);

        var pendingMessage = new PendingMessage
        {
            Receiver = CurrentContentId,
            Session = this.Session,
            ContentId = 0,
            AccountId = 0,
            LogKind = message.LogKind,
            SourceKind = message.SourceKind,
            TargetKind = message.TargetKind,
            Sender = message.Sender,
            Content = message.Message,
        };

        // Update colour codes.
        GlobalParametersCache.Refresh();

        // We delay messages to be handed off to the async processing thread
        // in the next tick, otherwise we can't get the content ID from the hook
        // below.
        PendingSync.Enqueue(pendingMessage);
    }

    // This hook is called immediately after receiving a message with the
    // message's content ID. If multiple messages are received in the same tick,
    // this will be called for each message immediately after ChatMessage is
    // called for each message.
    private unsafe void ContentIdResolver(RaptureLogModule* agent, ulong contentId, ulong accountId, int messageIndex, ushort worldId, ushort chatType)
    {
        try
        {
            ContentIdResolverHook?.Original(agent, contentId, accountId, messageIndex, worldId, chatType);
            if (PendingSync.Count == 0)
                return;

            PendingSync.Last().ContentId = contentId;
            PendingSync.Last().AccountId = accountId;
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Error in ContentIdResolver");
        }
    }

    private void ProcessMessage(PendingMessage pendingMessage)
    {
        var chatCode = new ChatCode(pendingMessage.LogKind, pendingMessage.SourceKind, pendingMessage.TargetKind);

        NameFormatting? formatting = null;
        if (pendingMessage.Sender.Payloads.Count > 0)
            formatting = FormatFor(chatCode.Type);

        var senderChunks = new List<Chunk>();
        if (formatting is { IsPresent: true })
        {
            senderChunks.Add(new TextChunk(ChunkSource.None, null, formatting.Before) { FallbackColor = chatCode.Type });
            senderChunks.AddRange(ChunkUtil.ToChunks(pendingMessage.Sender, ChunkSource.Sender, chatCode.Type));
            senderChunks.Add(new TextChunk(ChunkSource.None, null, formatting.After) { FallbackColor = chatCode.Type });
        }

        var contentChunks = ChunkUtil.ToChunks(pendingMessage.Content, ChunkSource.Content, chatCode.Type).ToList();
        var message = new Message(pendingMessage.Receiver, pendingMessage.ContentId, pendingMessage.AccountId, chatCode, senderChunks, contentChunks, pendingMessage.Sender, pendingMessage.Content);

        var isBattle = message.Code.IsBattle();
        var isCraftOrGather = message.Code.IsCraftOrGather();
        if ((!isBattle && !isCraftOrGather) || (isBattle && Plugin.Config.DatabaseBattleMessages) || (isCraftOrGather && Plugin.Config.DatabaseGatherCraftMessages))
            Store.UpsertMessage(message);

        lock (SessionLock)
        {
            if (pendingMessage.Session != Session || PendingAsync.IsAddingCompleted)
                return;

            var currentTabId = Plugin.CurrentTab.Identifier;
            var currentMatches = Plugin.CurrentTab.Matches(message);
            foreach (var tab in Plugin.Config.Tabs)
            {
                var unread = !(tab.UnreadMode == UnreadMode.Unseen && Plugin.CurrentTab != tab && currentMatches);

                if (tab.Matches(message))
                {
                    tab.AddMessage(message, unread);

                    if (tab.Identifier == currentTabId)
                        Plugin.ServerCore.SendNewMessage(message);
                }
            }
        }
    }

    public class NameFormatting
    {
        public string Before { get; private set; } = string.Empty;
        public string After { get; private set; } = string.Empty;
        public bool IsPresent { get; private set; } = true;

        public static NameFormatting Empty()
        {
            return new NameFormatting { IsPresent = false, };
        }

        public static NameFormatting Of(string before, string after)
        {
            return new NameFormatting
            {
                Before = before,
                After = after,
            };
        }
    }

    private NameFormatting FormatFor(ChatType type)
    {
        if (Formats.TryGetValue(type, out var cached))
            return cached;

        var formats = Sheets.LogKindSheet.GetRow((uint)type).Format.ToList();
        static bool IsStringParam(ReadOnlySePayload payload, byte num)
        {
            if (payload.MacroCode != MacroCode.String)
                return false;

            return payload.TryGetExpression(out var expr1)
                && expr1.TryGetParameterExpression(out var expressionType, out var operand)
                && expressionType == (byte)ExpressionType.LocalString
                && operand.TryGetInt(out var lstrIndex)
                && lstrIndex == num;
        }

        var firstStringParam = formats.FindIndex(payload => IsStringParam(payload, 1));
        var secondStringParam = formats.FindIndex(payload => IsStringParam(payload, 2));

        if (firstStringParam == -1 || secondStringParam == -1)
            return NameFormatting.Empty();

        var before = formats
            .GetRange(0, firstStringParam)
            .Where(payload => payload.Type == ReadOnlySePayloadType.Text)
            .Select(text => Encoding.UTF8.GetString(text.Body.Span));
        var after = formats
            .GetRange(firstStringParam + 1, secondStringParam - firstStringParam)
            .Where(payload => payload.Type == ReadOnlySePayloadType.Text)
            .Select(text => Encoding.UTF8.GetString(text.Body.Span)); // Can't use `ToString()` as it defaults to macro

        var nameFormatting = NameFormatting.Of(string.Join("", before), string.Join("", after));
        Formats[type] = nameFormatting;

        return nameFormatting;
    }

    private class PendingMessage
    {
        public ulong Receiver;
        public int Session;
        public ulong ContentId; // 0 if unknown
        public ulong AccountId; // 0 if unknown
        public XivChatType LogKind;
        public XivChatRelationKind SourceKind;
        public XivChatRelationKind TargetKind;
        public required SeString Sender;
        public required SeString Content;
    }
}
