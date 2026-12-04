using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using whr_wpf.Model;
using whr_wpf.Util;

namespace whr_web.Game;

internal sealed record LocalScenario(GameInfo Game, IReadOnlyList<string> Maps);

internal sealed record LocalResume(LocalScenario Scenario, int ActiveMap, bool ShowStationNames);

internal sealed class LocalGameFiles(IJSRuntime js) : IAsyncDisposable
{
    private const long MaximumFileSize = 16L * 1024 * 1024;
    private const long MaximumTotalSize = 64L * 1024 * 1024;
    private const long MaximumSaveSize = 129L * 1024 * 1024;
    internal const int MaximumSelectedFiles = 64;

    private static readonly HashSet<string> ScenarioNames = new(
        new[] { "index.mod", "town.csv", "line.csv", "longway.csv", "diagram.csv", "map.bmp" }
            .Concat(Enumerable.Range(1, ScenerioLoadUtil.MaximumMapCount).Select(number => $"map{number}.bmp")),
        StringComparer.Ordinal);
    private IJSObjectReference? module;

    public async Task<bool> SupportsFolderSelectionAsync()
    {
        module ??= await js.InvokeAsync<IJSObjectReference>("import", "./scenario-files.js");
        return await module.InvokeAsync<bool>("supportsFolderSelection");
    }

    public async Task<LocalScenario> LoadAsync(InputFileChangeEventArgs args, ElementReference? folderInput)
    {
        if (folderInput is not { } input)
        {
            CheckFileCount(args.FileCount);
            return await LoadFilesAsync(args.GetMultipleFiles(MaximumSelectedFiles));
        }

        module ??= await js.InvokeAsync<IJSObjectReference>("import", "./scenario-files.js");
        var indices = await module.InvokeAsync<int[]>("directFileIndices", input, MaximumSelectedFiles + 1);
        CheckFileCount(indices.Length);
        var allFiles = args.GetMultipleFiles(args.FileCount);
        var files = indices.Select(index => allFiles[index]).ToArray();
        if (!files.Any(file => file.Name.Equals("index.mod", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("index.mod が直接入っているシナリオフォルダーを選んでください。");
        return await LoadFilesAsync(files);
    }

    private static void CheckFileCount(int count)
    {
        if (count > MaximumSelectedFiles)
            throw new InvalidDataException($"選べるファイルは{MaximumSelectedFiles}件までです。");
    }

    private async Task<LocalScenario> LoadFilesAsync(IReadOnlyList<IBrowserFile> files)
    {
        var inputs = new Dictionary<string, IBrowserFile>(StringComparer.Ordinal);
        long total = 0;
        foreach (var file in files)
        {
            string name = file.Name.ToLowerInvariant();
            if (!ScenarioNames.Contains(name)) continue;
            if (!inputs.TryAdd(name, file)) throw new InvalidDataException($"{name} が複数選ばれています。");
            if (file.Size > MaximumFileSize || total + file.Size > MaximumTotalSize)
                throw new InvalidDataException("読み取るシナリオは1ファイル16 MB、合計64 MBまでです。");
            total += file.Size;
        }

        // 選択ファイルは決められた名前で、ブラウザ内の一時ファイルシステムだけに置く。
        var directory = Directory.CreateTempSubdirectory("whr-scenario-");
        var urls = new List<string>();
        try
        {
            foreach (var (name, file) in inputs)
            {
                await using var source = file.OpenReadStream(MaximumFileSize);
                await using var target = File.Create(Path.Combine(directory.FullName, name));
                await source.CopyToAsync(target);
            }

            var maps = new List<string>();
            var game = ScenerioLoadUtil.LoadFile(directory.FullName, map =>
            {
                if (!File.Exists(map)) throw new InvalidDataException($"{Path.GetFileName(map)} が見つかりません。");
                maps.Add(map);
            });
            if (game.Modes.Count == 0) throw new InvalidDataException("開始できるモードがありません。");

            module ??= await js.InvokeAsync<IJSObjectReference>("import", "./scenario-files.js");
            foreach (string map in maps)
            {
                byte[] bytes = await File.ReadAllBytesAsync(map);
                try { urls.Add(await module.InvokeAsync<string>("decodeMap", bytes, "image/bmp")); }
                catch (JSException error)
                {
                    throw new InvalidDataException($"{Path.GetFileName(map)} を地図画像として表示できません。", error);
                }
            }
            return new LocalScenario(game, urls);
        }
        catch
        {
            await ReleaseAsync(urls);
            throw;
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    public async Task<LocalResume> ResumeAsync(IBrowserFile file)
    {
        if (!Path.GetExtension(file.Name).Equals(GameSaveArchive.Extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{GameSaveArchive.Extension} のファイルを選んでください。");
        if (file.Size > MaximumSaveSize) throw new InvalidDataException("セーブファイルが129 MBを超えています。");
        using var input = new MemoryStream();
        await using (var source = file.OpenReadStream(MaximumSaveSize))
            await source.CopyToAsync(input);
        input.Position = 0;
        var saved = GameSaveArchive.ReadFromStream(input);

        module ??= await js.InvokeAsync<IJSObjectReference>("import", "./scenario-files.js");
        var urls = new List<string>();
        try
        {
            foreach (var image in saved.MapImages)
                urls.Add(await module.InvokeAsync<string>("decodeMap", image, "image/png"));
        }
        catch (JSException error)
        {
            await ReleaseAsync(urls);
            throw new InvalidDataException($"セーブの地図 {urls.Count + 1} を表示できません。", error);
        }
        return new LocalResume(new LocalScenario(saved.Game, urls), saved.ActiveMapNumber, saved.ShowStationNames);
    }

    public async Task SaveAsync(GameInfo game, IReadOnlyList<string> maps, int activeMap, bool showStationNames)
    {
        module ??= await js.InvokeAsync<IJSObjectReference>("import", "./scenario-files.js");
        var images = new List<byte[]>();
        foreach (var map in maps) images.Add(await module.InvokeAsync<byte[]>("toPng", map));

        using var output = new MemoryStream();
        GameSaveArchive.WriteToStream(output, game, images, activeMap, showStationNames);
        string name = $"世界鉄道網-{game.Year}-{game.Month:D2}-{game.Week}{GameSaveArchive.Extension}";
        await module.InvokeVoidAsync("downloadSave", output.ToArray(), name);
    }

    public async ValueTask ReleaseAsync(IReadOnlyList<string> urls)
    {
        if (module is not null && urls.Count > 0) await module.InvokeVoidAsync("releaseMaps", urls);
    }

    public async ValueTask DisposeAsync()
    {
        if (module is not null) await module.DisposeAsync();
    }
}
