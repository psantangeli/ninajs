using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.ClearScript.JavaScript;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NinaJs;

/// <summary>The network and the disk, for the script's fetch and fs. Both are off until the user turns them on in the plugin's options.</summary>
public static class Access {
    const string Where = " is off for scripts. It can be turned on on NINA's Plugins page, under JavaScript";
    public static void Network() { if (!Options.NetworkAllowed) throw new InvalidOperationException("Network access" + Where); }
    public static void Files() { if (!Options.FilesAllowed) throw new InvalidOperationException("File access" + Where); }

    /// <summary>Content on its way to the script, which makes the array that it is copied into.</summary>
    public sealed class Bytes(byte[] all) {
        public int Length => all.Length;
        public void Fill(object array) { if (all.Length > 0) ((IArrayBufferView)array).WriteBytes(all, 0, (ulong)all.Length, 0); }
        public string Text(string encoding) => Decode(all, encoding);
    }

    static Encoding? Named(string e) => e.ToLowerInvariant() switch { "utf8" or "utf-8" => new UTF8Encoding(false), "utf16le" or "utf-16le" or "ucs2" => new UnicodeEncoding(false, false), "latin1" or "binary" or "ascii" => Encoding.Latin1, "base64" or "hex" => null, _ => throw new ArgumentException($"Unknown encoding: {e}. There is utf8, utf16le, latin1, base64 and hex") };
    static string Decode(byte[] b, string encoding) => Named(encoding) is { } e ? e.GetString(b) is ['\uFEFF', .. var rest] ? rest : e.GetString(b) : encoding.Equals("hex", StringComparison.OrdinalIgnoreCase) ? Convert.ToHexString(b).ToLowerInvariant() : Convert.ToBase64String(b);
    public static byte[] Encode(string s, string encoding) => Named(encoding) is { } e ? e.GetBytes(s) : encoding.Equals("hex", StringComparison.OrdinalIgnoreCase) ? Convert.FromHexString(s) : Convert.FromBase64String(s);
    /// <summary>A text or an array of the script.</summary>
    public static byte[] Content(object data, string encoding) => data switch { string s => Encode(s, encoding), IArrayBufferView v => v.GetBytes(), IArrayBuffer b => b.GetBytes(), _ => throw new ArgumentException("Give a text or a Uint8Array. For an object, use JSON.stringify") };

    // --- Network

    static readonly HttpClient client = new(new SocketsHttpHandler { UseCookies = false, AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = Timeout.InfiniteTimeSpan };

    public sealed class Answer(int status, string text, string url, string headers, Bytes body) { public int Status => status; public string StatusText => text; public string Url => url; public string Headers => headers; public Bytes Body => body; }

    public static async Task<Answer> Fetch(string url, string method, string headers, byte[]? body, double ms, CancellationToken stop) {
        Network();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var to) || to.Scheme is not ("http" or "https")) throw new ArgumentException($"fetch needs a whole address that starts with http:// or https://, not \"{url}\"");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop); limit.CancelAfter(TimeSpan.FromMilliseconds(Math.Clamp(ms, 1, 86400000)));
        using var ask = new HttpRequestMessage(new HttpMethod(method), to);
        if (body != null) ask.Content = new ByteArrayContent(body);
        foreach (var h in JArray.Parse(headers)) {
            var (name, value) = ((string)h[0]!, (string)h[1]!);
            if (name.Equals("content-length", StringComparison.OrdinalIgnoreCase)) continue;
            bool ok; try { ok = ask.Headers.TryAddWithoutValidation(name, value) || ask.Content == null || ask.Content.Headers.TryAddWithoutValidation(name, value); } catch (Exception) { ok = false; }
            if (!ok) throw new ArgumentException($"fetch cannot send the header {name}");
        }
        if (!ask.Headers.Contains("User-Agent")) ask.Headers.TryAddWithoutValidation("User-Agent", "NINA-JavaScript");
        try {
            using var got = await client.SendAsync(ask, limit.Token).ConfigureAwait(false);
            var all = got.Headers.Concat(got.Content.Headers).Select(h => new[] { h.Key.ToLowerInvariant(), string.Join(", ", h.Value) });
            return new((int)got.StatusCode, got.ReasonPhrase ?? "", (got.RequestMessage?.RequestUri ?? to).AbsoluteUri, JsonConvert.SerializeObject(all), new(await got.Content.ReadAsByteArrayAsync(limit.Token).ConfigureAwait(false)));
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { throw new TimeoutException($"{to.Host} did not answer within {ms / 1000:0.#} seconds"); }
        catch (HttpRequestException e) { throw new IOException("fetch failed: " + (e.InnerException?.Message ?? e.Message)); }
    }

    // --- Disk. Errors start with the codes that Node uses, which the prelude puts into error.code

    static T Try<T>(string what, string path, Func<T> f) {
        Files();
        try { return f(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException) {
            var (code, text) = e switch {
                Coded c => (c.Code, c.Message), FileNotFoundException or DirectoryNotFoundException or DriveNotFoundException => ("ENOENT", "no such file or directory"),
                UnauthorizedAccessException => what is "read" or "write" && Directory.Exists(path) ? ("EISDIR", "illegal operation on a directory") : ("EPERM", "operation not permitted"),
                _ => (e.HResult & 0xFFFF) switch { 32 or 33 => ("EBUSY", "the file is in use"), 80 or 183 => ("EEXIST", "file already exists"), 145 => ("ENOTEMPTY", "directory not empty"), 112 => ("ENOSPC", "no space left on the disk"), _ => ("EIO", e.Message) } };
            throw new IOException($"{code}: {text}, {what} '{path}'");
        }
    }
    sealed class Coded(string code, string text) : IOException(text) { public string Code => code; }

    public static Bytes Read(string path) => Try("read", path, () => { using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var m = new MemoryStream(); f.CopyTo(m); return new Bytes(m.ToArray()); });
    /// <param name="flag">As in Node: w replaces, a adds at the end, and with x the file must not exist yet.</param>
    public static string Write(string path, byte[] data, string flag) => Try("write", path, () => {
        var mode = flag switch { "w" => FileMode.Create, "a" => FileMode.Append, "wx" or "ax" => FileMode.CreateNew, _ => throw new ArgumentException($"Unknown flag \"{flag}\". There is w, a, wx and ax") };
        using var f = new FileStream(path, mode, FileAccess.Write, FileShare.Read); f.Write(data); return "null"; });

    /// <summary>Everything that is neither reading nor writing contents. The answer is JSON.</summary>
    public static string Do(string what, string path, string to, bool deep) => Try(what, path, () => {
        FileSystemInfo There() => Directory.Exists(path) ? new DirectoryInfo(path) : File.Exists(path) ? new FileInfo(path) : throw new FileNotFoundException();
        switch (what) {
            case "exists": return Path.Exists(path) ? "true" : "false";
            case "stat": { var i = There(); return JsonConvert.SerializeObject(new { size = (i as FileInfo)?.Length ?? 0, folder = i is DirectoryInfo, modified = Ms(i.LastWriteTimeUtc), created = Ms(i.CreationTimeUtc) }); }
            case "readdir": {
                if (File.Exists(path)) throw new Coded("ENOTDIR", "not a directory");
                var o = new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = deep, AttributesToSkip = deep ? FileAttributes.ReparsePoint : 0 };
                return JsonConvert.SerializeObject(new DirectoryInfo(path).EnumerateFileSystemInfos("*", o).OrderBy(i => i.FullName, StringComparer.OrdinalIgnoreCase).Select(i => new { name = Path.GetRelativePath(path, i.FullName), folder = i is DirectoryInfo }));
            }
            case "mkdir":
                if (Path.Exists(path) && !(deep && Directory.Exists(path))) throw new Coded("EEXIST", "file already exists");
                if (!deep && !Directory.Exists(Path.GetDirectoryName(path))) throw new DirectoryNotFoundException();
                Directory.CreateDirectory(path); break;
            // Deleting takes one file or one empty folder at a time
            case "unlink": if (There() is DirectoryInfo) throw new Coded("EPERM", "operation not permitted on a directory"); File.Delete(path); break;
            case "rmdir": if (There() is not DirectoryInfo) throw new Coded("ENOTDIR", "not a directory"); Directory.Delete(path, false); break;
            case "rename": if (There() is DirectoryInfo) Directory.Move(path, to); else File.Move(path, to, true); break;
            case "copyfile": if (There() is DirectoryInfo) throw new Coded("EISDIR", "illegal operation on a directory"); File.Copy(path, to, !deep); break;
            default: throw new ArgumentException(what);
        }
        return "null";
    });
    static long Ms(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeMilliseconds();

    /// <summary>For import ... from "fs". The names must be known before the module runs.</summary>
    internal static readonly (string Name, string[] Exports)[] Modules = [
        ("fs", ["promises", "readFileSync", "writeFileSync", "appendFileSync", "existsSync", "statSync", "readdirSync", "mkdirSync", "unlinkSync", "rmdirSync", "renameSync", "copyFileSync"]),
        ("fs/promises", ["readFile", "writeFile", "appendFile", "access", "stat", "readdir", "mkdir", "unlink", "rmdir", "rename", "copyFile"]),
        ("path", ["sep", "join", "resolve", "normalize", "isAbsolute", "basename", "dirname", "extname"]) ];

    internal const string Types = """
        /** Loads one of Node's modules that exist here: fs, fs/promises or path. Your own files come in with `include`. */
        declare function require(module: "fs" | "node:fs"): typeof import("fs");
        declare function require(module: "fs/promises" | "node:fs/promises"): typeof import("fs/promises");
        declare function require(module: "path" | "node:path"): typeof import("path");
        type BufferEncoding = "utf8" | "utf-8" | "utf16le" | "latin1" | "base64" | "hex";
        interface Buffer extends Uint8Array { toString(encoding?: BufferEncoding): string }
        declare const Buffer: { from(data: string, encoding?: BufferEncoding): Buffer; from(data: ArrayBuffer | ArrayLike<number>): Buffer };
        type FileData = string | Uint8Array | ArrayBuffer;
        type WriteOptions = BufferEncoding | { encoding?: BufferEncoding; /** `a` adds at the end, `wx` fails if the file exists. */ flag?: "w" | "a" | "wx" | "ax" };
        interface Stats { size: number; mtime: Date; mtimeMs: number; birthtime: Date; birthtimeMs: number; isFile(): boolean; isDirectory(): boolean }
        interface Dirent { name: string; isFile(): boolean; isDirectory(): boolean }
        /** Files, as in Node. A path that is not complete starts at the folder of the main script. File access must be turned on in the plugin's options. */
        declare module "fs" {
          export const promises: typeof import("fs/promises");
          export function readFileSync(path: string, options: BufferEncoding | { encoding: BufferEncoding }): string;
          export function readFileSync(path: string): Buffer;
          export function writeFileSync(path: string, data: FileData, options?: WriteOptions): void;
          export function appendFileSync(path: string, data: FileData, options?: WriteOptions): void;
          export function existsSync(path: string): boolean;
          export function statSync(path: string): Stats;
          export function readdirSync(path: string, options: { withFileTypes: true; recursive?: boolean }): Dirent[];
          export function readdirSync(path: string, options?: { recursive?: boolean }): string[];
          export function mkdirSync(path: string, options?: { recursive?: boolean }): void;
          export function unlinkSync(path: string): void;
          export function rmdirSync(path: string): void;
          export function renameSync(from: string, to: string): void;
          export function copyFileSync(from: string, to: string): void;
          const all: typeof import("fs"); export default all;
        }
        declare module "fs/promises" {
          export function readFile(path: string, options: BufferEncoding | { encoding: BufferEncoding }): Promise<string>;
          export function readFile(path: string): Promise<Buffer>;
          export function writeFile(path: string, data: FileData, options?: WriteOptions): Promise<void>;
          export function appendFile(path: string, data: FileData, options?: WriteOptions): Promise<void>;
          export function access(path: string): Promise<void>;
          export function stat(path: string): Promise<Stats>;
          export function readdir(path: string, options: { withFileTypes: true; recursive?: boolean }): Promise<Dirent[]>;
          export function readdir(path: string, options?: { recursive?: boolean }): Promise<string[]>;
          export function mkdir(path: string, options?: { recursive?: boolean }): Promise<void>;
          export function unlink(path: string): Promise<void>;
          export function rmdir(path: string): Promise<void>;
          export function rename(from: string, to: string): Promise<void>;
          export function copyFile(from: string, to: string): Promise<void>;
          const all: typeof import("fs/promises"); export default all;
        }
        declare module "path" {
          export const sep: string;
          export function join(...parts: string[]): string; export function resolve(...parts: string[]): string; export function normalize(path: string): string; export function isAbsolute(path: string): boolean;
          export function basename(path: string, ending?: string): string; export function dirname(path: string): string; export function extname(path: string): string;
          const all: typeof import("path"); export default all;
        }
        declare module "node:fs" { export * from "fs"; export { default } from "fs"; }
        declare module "node:fs/promises" { export * from "fs/promises"; export { default } from "fs/promises"; }
        declare module "node:path" { export * from "path"; export { default } from "path"; }
        type HeadersInit = Headers | Record<string, string> | [string, string][];
        interface Headers { get(name: string): string | null; has(name: string): boolean; set(name: string, value: string): void; append(name: string, value: string): void; delete(name: string): void; forEach(f: (value: string, name: string) => void): void; entries(): IterableIterator<[string, string]>; keys(): IterableIterator<string>; values(): IterableIterator<string>; [Symbol.iterator](): IterableIterator<[string, string]> }
        declare const Headers: { new(init?: HeadersInit): Headers };
        interface URLSearchParams { get(name: string): string | null; getAll(name: string): string[]; has(name: string): boolean; set(name: string, value: string): void; append(name: string, value: string): void; delete(name: string): void; toString(): string; [Symbol.iterator](): IterableIterator<[string, string]> }
        declare const URLSearchParams: { new(init?: string | Record<string, any> | [string, any][]): URLSearchParams };
        interface AbortSignal { readonly timeout: number }
        /** Only a time limit for `fetch` exists here: `signal: AbortSignal.timeout(5000)`. */
        declare const AbortSignal: { timeout(milliseconds: number): AbortSignal };
        interface Response { /** True for a status from 200 to 299. */ readonly ok: boolean; readonly status: number; readonly statusText: string; readonly url: string; readonly headers: Headers; text(): Promise<string>; json(): Promise<any>; arrayBuffer(): Promise<ArrayBuffer>; bytes(): Promise<Uint8Array> }
        /**
         * Asks a web address, as in a browser. Network access must be turned on in the plugin's options. Gives up after five minutes, or after the time in `signal`.
         * ```
         * const answer = await fetch("https://example.com/status");
         * if (answer.ok) nina.log(await answer.json());
         * ```
         */
        declare function fetch(url: string, options?: { method?: string; headers?: HeadersInit; body?: string | Uint8Array | ArrayBuffer | URLSearchParams | null; signal?: AbortSignal }): Promise<Response>;

        """;
}
