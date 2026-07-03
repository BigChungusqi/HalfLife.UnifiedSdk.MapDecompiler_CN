using HalfLife.UnifiedSdk.MapDecompiler.Serialization;
using Serilog;
using Sledge.Formats.Bsp;
using Sledge.Formats.Map.Formats;
using Sledge.Formats.Map.Objects;
using Sledge.Formats.Texture.Wad;
using Sledge.Formats.Texture.Wad.Lumps;
using System.Diagnostics;
using WadVersion = Sledge.Formats.Texture.Wad.Version;

namespace HalfLife.UnifiedSdk.MapDecompiler.Jobs
{
    /// <summary>
    /// Used to decompile maps in a UI environment. Exceptions are caught and logged and will not be rethrown.
    /// </summary>
    public sealed class MapDecompilerFrontEnd
    {
        private static readonly QuakeMapFormat _format = new();

        private readonly Stopwatch _stopWatch = new();

        public MapDecompilerJobStatus Decompile(
            MapDecompilerJob job, DecompilerStrategy decompilerStrategy, DecompilerOptions decompilerOptions,
            bool generateWadFile,
            CancellationToken cancellationToken)
        {
            var logFileName = job.GetOutputFileName(MapDecompilerJobConstants.LogExtension);

            Directory.CreateDirectory(job.OutputDirectory);
            File.Delete(logFileName);

            const string outputTemplate = "{Message:lj}{NewLine}{Exception}";

            using var logger = new LoggerConfiguration()
                .WriteTo.Sink(new ForwardingSink(job.LogMessage, outputTemplate))
                .WriteTo.File(logFileName, outputTemplate: outputTemplate)
                .MinimumLevel.Information()
                .CreateLogger();

            logger.Information("任务开始于 {TimeStamp}", DateTimeOffset.Now);

            _stopWatch.Restart();

            var status = MapDecompilerJobStatus.Failed;

            try
            {
                // If we were already cancelled.
                cancellationToken.ThrowIfCancellationRequested();

                var (bspFile, mapFile) = DecompileBSPFile(logger, job, decompilerStrategy, decompilerOptions, cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                // Don't cancel past this point since we're writing files to disk now.
                WriteMapFile(logger, job, mapFile);

                if (generateWadFile)
                {
                    MaybeWriteWadFile(logger, job, bspFile);
                }

                status = MapDecompilerJobStatus.Done;
            }
            catch (OperationCanceledException)
            {
                logger.Information("反编译已取消");
                status = MapDecompilerJobStatus.Canceled;
            }
            catch (Exception e)
            {
                logger.Error(e, "反编译地图时发生错误");
            }

            _stopWatch.Stop();

            LogTimeElapsed(logger, true);

            return status;
        }

        private void LogTimeElapsed(ILogger logger, bool isTotal = false)
        {
            if (isTotal)
            {
                logger.Information("总耗时: {Time:dd\\.hh\\:mm\\:ss\\.fff}", _stopWatch.Elapsed);
            }
            else
            {
                logger.Information("耗时: {Time:dd\\.hh\\:mm\\:ss\\.fff}", _stopWatch.Elapsed);
            }
        }

        private (BspFile, MapFile) DecompileBSPFile(
            ILogger logger, MapDecompilerJob job, DecompilerStrategy decompilerStrategy, DecompilerOptions decompilerOptions, CancellationToken cancellationToken)
        {
            logger.Information("正在从 {BspFileName} 加载地图", job.BspFileName);

            BspFile bspFile;

            {
                using var stream = File.OpenRead(job.BspFileName);

                logger.Information("正在反序列化BSP数据");

                var result = BspSerialization.Deserialize(stream);

                bspFile = result.BspFile;

                if (result.IsHLAlphaMap)
                {
                    logger.Information("将半条命Alpha版BSP数据（版本29）作为版本30反序列化");
                    logger.Information("如果这是Quake 1地图，反编译将失败");
                }
            }

            LogTimeElapsed(logger);

            logger.Information("使用 {DecompilerStrategy} 策略反编译地图", decompilerStrategy.Name);

            var mapFile = decompilerStrategy.Decompile(logger, bspFile, decompilerOptions, cancellationToken);

            LogTimeElapsed(logger);

            return (bspFile, mapFile);
        }

        private void WriteMapFile(ILogger logger, MapDecompilerJob job, MapFile mapFile)
        {
            logger.Information("正在写入 {MapFileName}", job.MapFileName);

            Directory.CreateDirectory(job.OutputDirectory);
            using var output = File.Open(job.MapFileName, FileMode.Create);

            MapSerialization.SerializeMap(_format, output, mapFile);

            LogTimeElapsed(logger);
        }

        private void MaybeWriteWadFile(ILogger logger, MapDecompilerJob job, BspFile bspFile)
        {
            if (bspFile.Textures.Any(t => t.NumMips > 0))
            {
                var wadFileName = job.GetOutputFileName(MapDecompilerJobConstants.WadExtension, "{0}_generated");

                logger.Information("正在写入 {WadFileName}", wadFileName);

                // Map has at least one embedded texture, create wad file.
                WadFile wadFile = new(WadVersion.Wad3);

                foreach (var texture in bspFile.Textures.Where(t => t.NumMips > 0))
                {
                    logger.Information("正在添加纹理 {Name}", texture.Name);

                    MipTextureLump lump = new()
                    {
                        Name = texture.Name,
                        Width = texture.Width,
                        Height = texture.Height,
                        NumMips = texture.NumMips,
                        MipData = texture.MipData,
                        Palette = texture.Palette
                    };

                    wadFile.AddLump(texture.Name, lump);
                }

                logger.Information("已添加 {Count} 个纹理", wadFile.Lumps.Count());

                Directory.CreateDirectory(job.OutputDirectory);
                using var stream = File.Open(wadFileName, FileMode.Create);

                wadFile.Write(stream);

                LogTimeElapsed(logger);
            }
        }
    }
}
