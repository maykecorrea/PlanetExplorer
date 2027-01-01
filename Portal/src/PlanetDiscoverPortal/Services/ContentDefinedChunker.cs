using System.IO;
using System.Security.Cryptography;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

public readonly record struct ScannedChunk(long Offset, int Size, string Sha256);

/// <summary>
/// Chunker de conteúdo variável (gear hash, estilo FastCDC com máscaras normalizadas).
/// DEVE produzir exatamente os mesmos cortes que Portal/scripts/cdc.mjs (publicador no CI).
/// Os cortes dependem só dos últimos ~32 bytes, então inserir/remover dados no meio de um arquivo
/// só altera os blocos vizinhos — o resto continua idêntico (e é reaproveitado do disco local).
/// </summary>
public sealed class GearChunker
{
    private static readonly uint[] Gear = BuildGear();

    private readonly int _min, _avg, _max;
    private readonly uint _maskS, _maskL;
    private readonly IncrementalHash _sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private uint _h;
    private int _len;

    public GearChunker(int min, int avg, int max)
    {
        _min = min; _avg = avg; _max = max;
        int bits = (int)Math.Round(Math.Log2(avg));
        _maskS = ((1u << (bits + 1)) - 1u) << (31 - bits);
        _maskL = ((1u << (bits - 1)) - 1u) << (33 - bits);
    }

    private static uint[] BuildGear()
    {
        var g = new uint[256];
        uint s = 0x9E3779B1u;
        for (int i = 0; i < 256; i++)
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            g[i] = s;
        }
        return g;
    }

    /// <summary>Alimenta bytes; chama onChunk(tamanho, sha256hex) a cada corte.</summary>
    public void Push(ReadOnlySpan<byte> buf, Action<int, string> onChunk)
    {
        int start = 0, n = buf.Length;
        for (int i = 0; i < n; i++)
        {
            if (_len < _min - 64)
            {
                int sk = Math.Min(_min - 64 - _len, n - i);
                _len += sk; i += sk;
                if (i >= n) break;
            }
            _h = unchecked((_h << 1) + Gear[buf[i]]);
            _len++;
            if (_len < _min) continue;
            if (_len >= _max || (_h & (_len < _avg ? _maskS : _maskL)) == 0)
            {
                _sha.AppendData(buf.Slice(start, i + 1 - start));
                start = i + 1;
                onChunk(_len, Convert.ToHexString(_sha.GetHashAndReset()).ToLowerInvariant());
                _h = 0; _len = 0;
            }
        }
        if (start < n) _sha.AppendData(buf.Slice(start, n - start));
    }

    public void End(Action<int, string> onChunk)
    {
        if (_len > 0)
        {
            onChunk(_len, Convert.ToHexString(_sha.GetHashAndReset()).ToLowerInvariant());
            _len = 0; _h = 0;
        }
    }

    /// <summary>Varre um arquivo local inteiro e devolve (offset, tamanho, sha256) de cada bloco CDC.</summary>
    public static async Task<List<ScannedChunk>> ScanFileAsync(string path, ChunkingInfo p, CancellationToken ct, Action<long>? onBytesRead = null)
    {
        var result = new List<ScannedChunk>();
        var chunker = new GearChunker(p.Min, p.Avg, p.Max);
        long offset = 0;
        void Add(int len, string sha) { result.Add(new ScannedChunk(offset, len, sha)); offset += len; }
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan | FileOptions.Asynchronous);
        var buf = new byte[1 << 20];
        int r;
        while ((r = await fs.ReadAsync(buf.AsMemory(0, buf.Length), ct).ConfigureAwait(false)) > 0)
        {
            chunker.Push(buf.AsSpan(0, r), Add);
            if (r > 0) onBytesRead?.Invoke(r);
        }
        chunker.End(Add);
        return result;
    }
}
