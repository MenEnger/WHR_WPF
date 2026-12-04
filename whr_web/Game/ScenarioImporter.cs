using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using whr_wpf.Model;
using whr_wpf.Util;

namespace whr_web.Game;

internal sealed record LocalScenario(GameInfo Game, IReadOnlyList<string> Maps);

internal sealed class ScenarioImporter(IJSRuntime js) : IAsyncDisposable
{
    private const long MaximumFileSize = 16L * 1024 * 1024;
    private const long MaximumTotalSize = 64L * 1024 * 1024;
    public const int MaximumSelectedFiles = 64;

    private static readonly HashSet<string> ScenarioNames = new(
        new[] { "index.mod", "town.csv", "line.csv", "longway.csv", "diagram.csv", "map.bmp" }
            .Concat(Enumerable.Range(1, ScenerioLoadUtil.MaximumMapCount).Select(number => $"map{number}.bmp")),
        StringComparer.Ordinal);
    private IJSObjectReference? module;

    public async Task<LocalScenario> LoadAsync(IReadOnlyList<IBrowserFile> files)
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
                try { urls.Add(await module.InvokeAsync<string>("decodeMap", bytes)); }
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

    public async ValueTask ReleaseAsync(IReadOnlyList<string> urls)
    {
        if (module is not null && urls.Count > 0) await module.InvokeVoidAsync("releaseMaps", urls);
    }

    public async ValueTask DisposeAsync()
    {
        if (module is not null) await module.DisposeAsync();
    }
}
