using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using GlassChat.Http;
using GlassChat.Util;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Utility;
using Dalamud.Bindings.ImGui;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace GlassChat;

public static class EmoteCache
{
    private static readonly string[] NotWorking =
    [
        ":tf:", "(ditto)", "c!", "h!", "l!", "M&Mjc", "LUL3D", "p!",
        "POLICE2", "r!", "Pussy", "s!", "v!", "w!", "x0r6ztGiggle",
        "z!", "xar2EDM", "iron95Pls", "Clap2", "AlienPls3", "Life",
        "peepoPogClimbingTreeHard4House", "monkaGIGAftRobertDowneyJr",
        "DogLookingSussyAndCold", "DICKS"
    ];

    private const string BetterTTV = "https://api.betterttv.net/3";
    private const string GlobalEmotes = $"{BetterTTV}/cached/emotes/global";
    private const string EmotePath = "https://cdn.betterttv.net/emote/{0}/3x";

    [Serializable]
    public struct Emote()
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("imageType")]
        public string ImageType { get; set; } = string.Empty;
    }

    public enum LoadingState
    {
        Unloaded,
        Loading,
        Done
    }

    // All of this data is uninitalized while State is not `LoadingState.Done`
    public static volatile LoadingState State = LoadingState.Unloaded;

    private static Dictionary<string, Emote> Cache = new();
    private static readonly Dictionary<string, EmoteBase> EmoteImages = new();

    public static string[] SortedCodeArray = [];

    private static readonly BackgroundWork Loads = new();
    private static bool Closed;

    public static void LoadData()
    {
        lock (EmoteImages)
        {
            if (Closed || State != LoadingState.Unloaded)
                return;

            State = LoadingState.Loading;
            Loads.Run(LoadCatalog);
        }
    }

    private static async Task LoadCatalog(CancellationToken token)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var global = await ServerCore.HttpClient.GetStringAsync(GlobalEmotes, token);
                var local = await File.ReadAllTextAsync(Path.Combine(Plugin.Interface.AssemblyLocation.Directory!.FullName, "SharedEmoteList.json"), token);
                var catalog = new Dictionary<string, Emote>();
                foreach (var json in new[] { global, local })
                    foreach (var emote in JsonSerializer.Deserialize<Emote[]>(json) ?? throw new JsonException())
                        if (!NotWorking.Contains(emote.Code))
                            catalog.TryAdd(emote.Code, emote);

                SortedCodeArray = catalog.Keys.Order().ToArray();
                Cache = catalog;
                State = LoadingState.Done;
                return;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                Plugin.Log.Warning(ex, $"Emote catalogue load failed (attempt {attempt}/3)");
                if (attempt < 3)
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 5), token);
            }
        }

        // Saving settings can retry after a longer outage.
        State = LoadingState.Unloaded;
    }

    public static void Dispose()
    {
        lock (EmoteImages)
            Closed = true;
        Loads.Dispose();
        foreach (var emote in EmoteImages.Values)
            emote.InnerDispose();
        EmoteImages.Clear();
    }

    public static bool Exists(string code)
    {
        return State is LoadingState.Done && Cache.ContainsKey(code);
    }

    public static EmoteBase? GetEmote(string code)
    {
        if (State is not LoadingState.Done)
            return null;

        if (!Cache.TryGetValue(code, out var emoteDetail))
            return null;

        lock (EmoteImages)
        {
            if (Closed)
                return null;
            if (EmoteImages.TryGetValue(emoteDetail.Id, out var emote))
                return emote;

            emote = emoteDetail.ImageType == "gif" ? new ImGuiGif() : new ImGuiEmote();
            EmoteImages.Add(emoteDetail.Id, emote);
            Loads.Run(token => emote.Load(emoteDetail, token));
            return emote;
        }
    }

    public abstract class EmoteBase
    {
        public volatile bool Failed;
        public volatile bool IsLoaded;

        public byte[] RawData = [];

        protected IDalamudTextureWrap? Texture;

        public virtual void Draw(Vector2 size)
        {
            ImGui.Image(Texture!.Handle, size);
        }

        public abstract Task Load(Emote emote, CancellationToken token);

        protected async Task<byte[]> LoadAsync(Emote emote, CancellationToken token)
        {
            var dir = Path.Join(Plugin.Interface.ConfigDirectory.FullName, "EmoteCacheV1");
            Directory.CreateDirectory(dir);

            var filePath = Path.Join(dir, $"{emote.Id}.{emote.ImageType}");
            if (File.Exists(filePath))
            {
                RawData = await File.ReadAllBytesAsync(filePath, token);
            }
            else
            {
                RawData = await ServerCore.HttpClient.GetByteArrayAsync(EmotePath.Format(emote.Id), token);

                await using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
                stream.Write(RawData, 0, RawData.Length);
            }

            return RawData;
        }

        public abstract void InnerDispose();
    }

    public sealed class ImGuiEmote : EmoteBase
    {
        public override async Task Load(Emote emote, CancellationToken token)
        {
            try
            {
                var image = await LoadAsync(emote, token);
                if (image.Length <= 0)
                    return;

                Texture = await Plugin.TextureProvider.CreateFromImageAsync(image, cancellationToken: token);
                IsLoaded = true;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Failed = true;
                Plugin.Log.Error(ex, $"Unable to load {emote.Code} with id {emote.Id}");
            }
        }

        public override void InnerDispose()
        {
            Texture?.Dispose();
        }
    }

    public sealed class ImGuiGif : EmoteBase
    {
        private List<(IDalamudTextureWrap Texture, float Delay)> Frames = [];
        private float FrameTimer;
        private int CurrentFrame;
        private ulong GlobalFrameCount;

        public override void Draw(Vector2 size)
        {
            if (Frames.Count == 0)
                return;

            if (CurrentFrame >= Frames.Count)
            {
                CurrentFrame = 0;
                FrameTimer = -1f;
            }

            var frame = Frames[CurrentFrame];
            if (FrameTimer <= 0.0f)
                FrameTimer = frame.Delay;

            ImGui.Image(frame.Texture.Handle, size);

            if (GlobalFrameCount == Plugin.Interface.UiBuilder.FrameCount)
                return;

            GlobalFrameCount = Plugin.Interface.UiBuilder.FrameCount;

            FrameTimer -= ImGui.GetIO().DeltaTime;
            if (FrameTimer <= 0f)
                CurrentFrame++;
        }

        public override void InnerDispose()
        {
            Frames.ForEach(f => f.Texture.Dispose());
            Frames.Clear();
        }

        public override async Task Load(Emote emote, CancellationToken token)
        {
            var frames = new List<(IDalamudTextureWrap Tex, float Delay)>();
            try
            {
                var image = await LoadAsync(emote, token);
                if (image.Length <= 0)
                    return;

                using var ms = new MemoryStream(image);
                using var img = Image.Load<Rgba32>(ms);
                if (img.Frames.Count == 0)
                    return;

                foreach (var frame in img.Frames)
                {
                    token.ThrowIfCancellationRequested();
                    var delay = frame.Metadata.GetGifMetadata().FrameDelay / 100f;

                    // Follows the same pattern as browsers, anything under 0.02s delay will be rounded up to 0.1s
                    if (delay < 0.02f)
                        delay = 0.1f;

                    var buffer = new byte[4 * frame.Width * frame.Height];
                    frame.CopyPixelDataTo(buffer);
                    var tex = await Plugin.TextureProvider.CreateFromRawAsync(RawImageSpecification.Rgba32(frame.Width, frame.Height), buffer, cancellationToken: token);
                    frames.Add((tex, delay));
                }

                Frames = frames;
                IsLoaded = true;
            }
            catch (Exception ex)
            {
                Failed = true;
                if (!token.IsCancellationRequested)
                    Plugin.Log.Error(ex, $"Unable to load {emote.Code} with id {emote.Id}");
            }
            finally
            {
                if (!IsLoaded)
                    frames.ForEach(frame => frame.Tex.Dispose());
            }
        }
    }
}