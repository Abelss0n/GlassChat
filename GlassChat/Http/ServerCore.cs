using GlassChat.Http.MessageProtocol;
using GlassChat.Ui.Handler;
using Dalamud.Plugin.Services;

namespace GlassChat.Http;

public class ServerCore : IAsyncDisposable
{
    public static readonly HttpClient HttpClient = new();

    public readonly Plugin Plugin;
    public readonly SendHandler SendHandler;
    private readonly HostContext HostContext;
    private int Session;
    internal int SessionId => Volatile.Read(ref Session);

    public void ClearSession()
    {
        Interlocked.Increment(ref Session);
        foreach (var client in HostContext.EventConnections)
        {
            client.OutboundQueue.Clear();
            client.OutboundQueue.Enqueue(new BulkMessagesEvent(new Messages([])));
        }
    }

    public ServerCore(Plugin plugin)
    {
        Plugin = plugin;

        SendHandler = new SendHandler(plugin);
        HostContext = new HostContext(this);

        Plugin.Framework.Update += FrameworkUpdate;
    }

    public async ValueTask DisposeAsync()
    {
        Plugin.Framework.Update -= FrameworkUpdate;
        Interlocked.Increment(ref Session);
        await HostContext.DisposeAsync().ConfigureAwait(false);
    }

    private void FrameworkUpdate(IFramework _)
    {
        foreach (var (idx, tab) in Plugin.Config.Tabs.Index())
        {
            if (tab.Unread == tab.LastSendUnread)
                continue;

            tab.LastSendUnread = tab.Unread;
            foreach (var eventServer in HostContext.EventConnections)
                eventServer.OutboundQueue.Enqueue(new ChatTabUnreadStateEvent(new ChatTabUnreadState(idx, tab.Unread)));
        }
    }

    #region SSE Helper
    public async Task PrepareNewClient(SSEConnection sse)
    {
        // This takes long, so keep it outside the next frame
        var session = SessionId;
        var messages = await HostContext.Processing.GetAllMessages();

        // Using the bulk message event to clear everything on the client side that may still exist
        await Plugin.Framework.RunOnTick(() =>
        {
            if (!HostContext.IsActive || session != SessionId)
                return;
            sse.OutboundQueue.Enqueue(new BulkMessagesEvent(messages));

            sse.OutboundQueue.Enqueue(new SwitchChannelEvent(HostContext.Processing.GetCurrentChannel()));
            sse.OutboundQueue.Enqueue(new ChannelListEvent(HostContext.Processing.GetValidChannels()));

            sse.OutboundQueue.Enqueue(new ChatTabSwitchedEvent(HostContext.Processing.GetCurrentTab()));
            sse.OutboundQueue.Enqueue(new ChatTabListEvent(HostContext.Processing.GetAllTabs()));
        }, cancellationToken: Plugin.Work.Token);
    }

    public void SendNewMessage(Message message)
    {
        if (!HostContext.IsActive)
            return;

        var session = SessionId;
        try
        {
            Plugin.Framework.RunOnTick(() =>
            {
                if (!HostContext.IsActive || session != SessionId)
                    return;
                var bundledResponse = new NewMessageEvent(HostContext.Processing.ReadMessageContent(message));
                foreach (var eventServer in HostContext.EventConnections)
                    eventServer.OutboundQueue.Enqueue(bundledResponse);
            }, cancellationToken: Plugin.Work.Token);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Sending message over SSE failed.");
        }
    }

    public void SendBulkMessageList()
    {
        if (!HostContext.IsActive)
            return;

        var session = SessionId;
        try
        {
            Plugin.Framework.RunOnTick(async () =>
            {
                if (!HostContext.IsActive || session != SessionId)
                    return;
                var bulk = new BulkMessagesEvent(new Messages(await HostContext.Processing.ReadMessageList()));
                if (!HostContext.IsActive || session != SessionId)
                    return;
                foreach (var eventServer in HostContext.EventConnections)
                    eventServer.OutboundQueue.Enqueue(bulk);
            }, cancellationToken: Plugin.Work.Token);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Sending channel switch over SSE failed.");
        }
    }

    public void SendChannelSwitch(Chunk[] channelName)
    {
        if (!HostContext.IsActive)
            return;

        var session = SessionId;
        try
        {
            Plugin.Framework.RunOnTick(() =>
            {
                if (!HostContext.IsActive || session != SessionId)
                    return;
                var bundledResponse = new SwitchChannelEvent(new SwitchChannel(HostContext.Processing.ReadChannelName(channelName)));
                foreach (var eventServer in HostContext.EventConnections)
                    eventServer.OutboundQueue.Enqueue(bundledResponse);
            }, cancellationToken: Plugin.Work.Token);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Sending channel switch over SSE failed.");
        }
    }

    public void SendChannelList()
    {
        if (!HostContext.IsActive)
            return;

        var session = SessionId;
        try
        {
            Plugin.Framework.RunOnTick(() =>
            {
                if (!HostContext.IsActive || session != SessionId)
                    return;
                var bundledResponse = new ChannelListEvent(HostContext.Processing.GetValidChannels());
                foreach (var eventServer in HostContext.EventConnections)
                    eventServer.OutboundQueue.Enqueue(bundledResponse);
            }, cancellationToken: Plugin.Work.Token);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Sending channel switch over SSE failed.");
        }
    }

    public void SendNewLogin()
    {
        if (!HostContext.IsActive)
            return;

        var session = SessionId;
        try
        {
            Plugin.Framework.RunOnTick(async () =>
            {
                foreach (var eventServer in HostContext.EventConnections)
                {
                    if (!HostContext.IsActive || session != SessionId)
                        return;
                    await PrepareNewClient(eventServer);
                }
            }, cancellationToken: Plugin.Work.Token);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Preparing all clients after login failed.");
        }
    }
    #endregion

    public void InvalidateSessions()
    {
        if (!HostContext.IsActive)
            return;

        Plugin.Config.AuthStore.Clear();
        Plugin.SaveConfig();
    }

    public bool IsActive()
    {
        return HostContext is { IsActive: true, Host.IsListening: true };
    }

    public bool IsStopping()
    {
        return HostContext is { IsActive: false, IsStopping: true };
    }


    public bool Start()
    {
        return HostContext.Start();
    }

    public void Run()
    {
        HostContext.Run();
    }

    public async ValueTask<bool> Stop()
    {
        return await HostContext.Stop();
    }
}