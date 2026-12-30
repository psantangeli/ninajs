// Turns every sequencer element NINA knows, built in or from a plugin, into a JavaScript function.
//   await nina.TakeExposure({ ExposureTime: 60 })
//   nina.triggers.DitherAfterExposures({ AfterExposures: 1 })
//   await nina.from("WhenPlugin").TakeExposure({ ... })      one plugin's version of a shared name
// Blocks are functions. Each has a real NINA instruction set behind it, and what is added inside ends with it.
//   await nina.target("M31", { ra: "00:42:44", dec: "+41:16:09" }, async () => { ... })
((host) => {
  Error.stackTraceLimit = 40; // blocks inside blocks make long traces
  // The block the script is in. The host answers each call in a turn of its own, so setting it again after every answer
  // keeps it right, also when parallel branches take turns.
  let cur = 0;
  // An error from the host knows nothing of the script, so it is given the lines that led to the call.
  const track = async (answer, trace) => {
    const id = cur;
    try { return await answer; }
    catch (e) { if (e instanceof Error) e.stack = `${e.name}: ${e.message}${trace.slice(trace.indexOf("\n"))}`; throw e; }
    finally { cur = id; }
  };
  const json = s => JSON.stringify(s ?? {});
  const settle = (name, all) => {
    if (all.length > 1 || all[0] != null && (typeof all[0] !== "object" || Array.isArray(all[0]))) throw new TypeError(`${name} takes one object with named settings: ${name}({ Setting: value })`);
    return json(all[0]);
  };
  // Functions of the script that stand for the instructions the user would put into an element. NINA gets their numbers.
  const functions = new Map(); let last = 0;
  const keep = f => { functions.set(++last, f); return last; };
  // Settings, then perhaps a function: X({ ... }), X({ ... }, async () => { ... }) or X(async () => { ... })
  const given = (name, all) => {
    const own = {}, rest = [...all]; let ids = [];
    if (typeof rest[0] !== "function" && typeof rest[1] === "function" && rest.length === 2 || typeof rest[0] === "function" && rest.length === 1) ids.push(own[""] = keep(rest.pop()));
    const text = settle(name, rest);
    for (const [k, v] of Object.entries(rest[0] ?? {})) if (typeof v === "function") ids.push(own[k] = keep(v));
    return { json: text, functions: JSON.stringify(own), drop: () => { for (const i of ids) functions.delete(i); } };
  };
  const named = (own, f) => new Proxy(own, {
    get: (t, name) => typeof name !== "string" || name === "then" ? undefined : Object.hasOwn(t, name) ? t[name] : f(name) });
  const elements = (prefix, own) => named({
    ...own,
    triggers: named({}, name => (...settings) => { const g = given(name, settings), t = host.AddTrigger(cur, prefix + name, g.json, g.functions); return { remove: () => { host.RemoveTrigger(t); } }; }),
    conditions: named({}, name => (...settings) => { settle(name, settings); return Object.freeze({ condition: prefix + name, settings: settings[0] ?? {} }); }),
    when: named({}, name => (...settings) => host.When(cur, prefix + name, settle(name, settings))),
  }, name => (...settings) => {
    const trace = new Error().stack, g = given(name, settings), run = track(host.Run(cur, prefix + name, g.json, trace, g.functions), trace);
    return g.functions === "{}" ? run : run.finally(g.drop);
  });

  // What the equipment reports, read anew each time: nina.camera.Temperature. A wrong name is an error, or a loop could wait for it forever.
  const read = text => JSON.parse(text, (_, v) => v && typeof v === "object" ? "$n" in v ? Number(v.$n) : "$d" in v ? new Date(v.$d) : v : v);
  // A promise of something with values in it. Without await those would all be undefined, and a script would quietly do the wrong thing.
  const value = (promise, call) => Object.setPrototypeOf(promise, new Proxy(Object.create(Promise.prototype), {
    get: (t, name, self) => { if (typeof name !== "string" || name in t || name === "toJSON") return Reflect.get(t, name, self); throw new TypeError(`${name} is not there yet, because await is missing. Write await before ${call}(...)`); } }));
  const devices = {};
  for (const [device, names] of Object.entries(JSON.parse(host.LiveNames()))) {
    const own = {}, get = name => read(host.Read(device, name));
    for (const name of names) Object.defineProperty(own, name, { enumerable: true, get: () => get(name) });
    Object.defineProperty(own, "toJSON", { value: () => Object.fromEntries((get("Connected") ? names : ["Connected"]).map(n => [n, get(n)])) });
    devices[device] = new Proxy(Object.preventExtensions(own), {
      get: (t, name) => { if (typeof name !== "string" || name in t || name === "then") return t[name]; throw new TypeError(`nina.${device} has no value ${name}. It has: ${names.join(", ")}`); },
      set: (t, name) => { throw new TypeError(`nina.${device}.${String(name)} can only be read. Instructions change the equipment`); } });
  }

  const body = (f, who) => { if (typeof f !== "function") throw new TypeError(`${who} needs a function: ${who}(..., async () => { ... })`); return f; };
  const block = async (kind, settings, f) => {
    const outer = cur;
    let id, result, error, failed = false;
    try { id = await host.Open(outer, kind, json(settings)); } catch (e) { cur = outer; throw e; }
    cur = id;
    try { result = await f(); } catch (e) { if (!host.Swallow(id, String(e?.message ?? e))) { failed = true; error = e; } }
    try { await host.Close(id); } catch (e) { if (!failed) { failed = true; error = e; } }
    cur = outer;
    if (failed) throw error;
    return result;
  };

  const angle = (v, what, most) => {
    const m = typeof v === "number" ? [, v < 0 ? "-" : "", Math.abs(v)] : /^\s*([+\-\u2212]?)\s*(\d+(?:\.\d+)?)(?:[^\d.]+(\d+(?:\.\d+)?))?(?:[^\d.]+(\d+(?:\.\d+)?))?[^\d.]*$/.exec(v ?? "");
    const parts = m && [Number(m[2]), Number(m[3] ?? 0), Number(m[4] ?? 0)];
    const size = parts && parts[0] + parts[1] / 60 + parts[2] / 3600;
    if (!parts || !(size <= most) || parts[1] >= 60 || parts[2] >= 60 || (what === "ra" && m[1] && m[1] !== "+")) throw new TypeError(`${what} ${JSON.stringify(v)} is not valid. ` + (what === "ra" ? 'Right ascension is in hours: "00:42:44" or 0.712' : 'Declination is in degrees: "+41:16:09" or 41.269'));
    return m[1] && m[1] !== "+" ? -size : size;
  };

  const atEnd = new Map();
  // Runs another file here, once. Its top-level functions, constants and classes can then be used by every file.
  globalThis.include = name => { const [error] = host.Include(cur, String(name), new Error().stack); if (error) throw error; };
  globalThis.nina = elements("", {
    log: (...a) => { host.Log(a.map(x => typeof x === "string" ? x : JSON.stringify(x)).join(" ")); },
    progress: (done, total, text) => { host.Progress(done, total, text ?? ""); },   // fills the panel's progress bar
    list: () => JSON.parse(host.List()),
    // A template saved on NINA's sequencer page, or a sequence file by its full path, run as one instruction
    template: name => { const trace = new Error().stack; return track(host.Template(cur, String(name), trace), trace); },
    templates: () => JSON.parse(host.Templates()),
    savedTarget: name => JSON.parse(host.SavedTarget(String(name))),
    savedTargets: () => JSON.parse(host.Targets()),
    planetariumTarget: () => { const trace = new Error().stack; return value((async () => JSON.parse(await track(host.Planetarium(), trace)))(), "nina.planetariumTarget"); },
    ...devices,
    switchValue: name => read(host.SwitchValue(String(name))),
    // The last light frame, once NINA has analysed and saved it, and all of them
    lastImage: () => { const trace = new Error().stack; return value((async () => read(await track(host.LastImage(cur), trace)))(), "nina.lastImage"); },
    images: () => read(host.Images()),
    from: plugin => elements(plugin + ":", {}),

    target: async (name, where, f) => {
      body(f, "nina.target");
      return await block("target", // await keeps the caller in stack traces
        { name: String(name), ra: angle(where?.ra, "ra", 24), dec: angle(where?.dec, "dec", 90), rotation: Number(where.rotation ?? 0) }, f);
    },
    block: async f => await block("block", null, body(f, "nina.block")),
    // Repeats while every condition holds. They are asked before each pass and each instruction, and some end a running instruction.
    loopWhile: async (conditions, f) => {
      body(f, "nina.loopWhile");
      const all = [conditions].flat();
      if (all.length === 0 || all.some(c => typeof c?.condition !== "string")) throw new TypeError("nina.loopWhile needs conditions such as nina.conditions.LoopCondition({ Iterations: 3 }). For a JavaScript condition use while (...)");
      let passes = 0;
      await block("loopWhile", all, async () => { while (host.Again(cur)) { const n = passes; await block("block", null, () => f(n)); passes++; } });
      return passes;
    },
    // Runs the functions side by side and waits for all of them
    parallel: async (...functions) => {
      const all = functions.flat(); all.forEach(f => body(f, "nina.parallel"));
      const outer = cur, ends = await Promise.allSettled(all.map(f => { cur = outer; return block("parallel", null, f); }));
      cur = outer;
      const failed = ends.find(e => e.status === "rejected"); if (failed) throw failed.reason;
      return ends.map(e => e.value);
    },
    // Runs when the current block or the script ends in any way, also after Stop
    atEnd: (f, { minutes = 30 } = {}) => { body(f, "nina.atEnd"); const n = host.AtEnd(cur, Number(minutes)); atEnd.set(cur + "/" + n, f); },
  });
  // --- What browsers and Node have, and V8 alone does not: fetch and fs. The host refuses both unless the user has turned them on.

  const give = (name, value) => Object.defineProperty(globalThis, name, { value, writable: true, configurable: true, enumerable: false });
  class Buffer extends Uint8Array {
    static from(data, encoding) { return typeof data === "string" ? filled(host.Encode(data, encoding ?? "utf8")) : data instanceof ArrayBuffer ? new Buffer(data) : super.from(data); }
    toString(encoding) { return host.Bytes(this).Text(encoding ?? "utf8"); }
  }
  const filled = bytes => { const b = new Buffer(bytes.Length); bytes.Fill(b); return b; };
  give("Buffer", Buffer);

  class Headers {
    #all = new Map();
    constructor(init) { if (init) for (const [k, v] of init[Symbol.iterator] ? init : Object.entries(init)) this.append(k, v); }
    get(name) { return this.#all.get(String(name).toLowerCase()) ?? null; }
    has(name) { return this.#all.has(String(name).toLowerCase()); }
    set(name, value) { this.#all.set(String(name).toLowerCase(), String(value).trim()); }
    append(name, value) { const old = this.get(name); this.set(name, old === null ? value : `${old}, ${value}`); }
    delete(name) { this.#all.delete(String(name).toLowerCase()); }
    forEach(f) { for (const [k, v] of this) f(v, k, this); }
    entries() { return [...this.#all].sort(([a], [b]) => a < b ? -1 : 1)[Symbol.iterator](); }
    keys() { return [...this].map(e => e[0])[Symbol.iterator](); }
    values() { return [...this].map(e => e[1])[Symbol.iterator](); }
    [Symbol.iterator]() { return this.entries(); }
    toJSON() { return Object.fromEntries(this); }
  }
  give("Headers", Headers);

  class URLSearchParams {
    #all = [];
    constructor(init = "") {
      const plain = s => decodeURIComponent(s.replaceAll("+", " "));
      if (typeof init === "string") { for (const p of init.replace(/^\?/, "").split("&")) if (p) { const [k, ...v] = p.split("="); this.append(plain(k), plain(v.join("="))); } }
      else for (const [k, v] of init[Symbol.iterator] ? init : Object.entries(init)) this.append(k, v);
    }
    append(k, v) { this.#all.push([String(k), String(v)]); }
    get(k) { return this.#all.find(e => e[0] === k)?.[1] ?? null; }
    getAll(k) { return this.#all.filter(e => e[0] === k).map(e => e[1]); }
    has(k) { return this.#all.some(e => e[0] === k); }
    delete(k) { this.#all = this.#all.filter(e => e[0] !== k); }
    set(k, v) { const e = this.#all.find(e => e[0] === k); if (!e) return this.append(k, v); e[1] = String(v); this.#all = this.#all.filter(x => x === e || x[0] !== k); }
    [Symbol.iterator]() { return this.#all.map(e => [...e])[Symbol.iterator](); }
    toString() { const code = s => encodeURIComponent(s).replaceAll("%20", "+").replace(/[!'()~]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase()); return this.#all.map(([k, v]) => `${code(k)}=${code(v)}`).join("&"); }
  }
  give("URLSearchParams", URLSearchParams);
  class AbortSignal { constructor(ms) { this.timeout = ms; } static timeout(ms) { if (!(ms >= 0)) throw new TypeError("AbortSignal.timeout needs a number of milliseconds"); return new AbortSignal(ms); } }
  give("AbortSignal", AbortSignal);

  class Response {
    #body;
    constructor(a) { this.#body = a.Body; this.ok = a.Status >= 200 && a.Status < 300; this.status = a.Status; this.statusText = a.StatusText; this.url = a.Url; this.headers = new Headers(JSON.parse(a.Headers)); }
    async text() { return this.#body.Text("utf8"); }
    async json() { return JSON.parse(this.#body.Text("utf8")); }
    async bytes() { const b = new Uint8Array(this.#body.Length); this.#body.Fill(b); return b; }
    async arrayBuffer() { return (await this.bytes()).buffer; }
  }
  const request = async (url, { method = "GET", headers, body, signal } = {}) => {
    host.Allow("network");
    const trace = new Error().stack, h = new Headers(headers); method = String(method).toUpperCase();
    if (signal != null && !(signal instanceof AbortSignal)) throw new TypeError("fetch: signal can only be AbortSignal.timeout(milliseconds) here");
    if (body != null && (method === "GET" || method === "HEAD")) throw new TypeError(`fetch: ${method} cannot have a body. Set the method, such as { method: "POST" }`);
    if (body instanceof URLSearchParams) { body = body.toString(); if (!h.has("content-type")) h.set("content-type", "application/x-www-form-urlencoded;charset=UTF-8"); }
    else if (typeof body === "string" && !h.has("content-type")) h.set("content-type", "text/plain;charset=UTF-8");
    return new Response(await track(host.Fetch(cur, String(url), method, JSON.stringify([...h]), body ?? null, signal?.timeout ?? 300000), trace));
  };
  give("fetch", (...a) => value(request(...a), "fetch"));

  // Every function once, for the two ways to call it: fs.readFileSync answers at once, fs.promises.readFile later
  const coded = e => { const m = /^(E[A-Z]+): /.exec(e?.message); if (m) e.code = m[1]; return e; };
  const now = f => { try { return f(); } catch (e) { throw coded(e); } };
  const later = async (f, trace) => { try { return await track(f(), trace); } catch (e) { throw coded(e); } };
  const place = (path, what) => { if (typeof path !== "string") throw new TypeError(`fs.${what}: the path must be a text`); return path; };
  const encoding = o => typeof o === "string" ? o : o?.encoding;
  const kind = folder => ({ isFile: () => !folder, isDirectory: () => folder });
  const files = {
    readFile: { args: (p, o) => ["Read", [p]], result: (b, p, o) => encoding(o) ? b.Text(encoding(o)) : filled(b) },
    writeFile: { args: (p, data, o) => ["Write", [p, data, encoding(o) ?? "utf8", o?.flag ?? "w"]] },
    appendFile: { args: (p, data, o) => ["Write", [p, data, encoding(o) ?? "utf8", o?.flag ?? "a"]] },
    stat: { args: p => ["Do", ["stat", p, "", false]], result: s => { const { size, folder, modified, created } = JSON.parse(s); return Object.assign(Object.create(kind(folder)), { size, mtimeMs: modified, mtime: new Date(modified), birthtimeMs: created, birthtime: new Date(created) }); } },
    readdir: { args: (p, o) => ["Do", ["readdir", p, "", !!o?.recursive]], result: (s, p, o) => JSON.parse(s).map(e => o?.withFileTypes ? Object.assign(Object.create(kind(e.folder)), { name: e.name }) : e.name) },
    mkdir: { args: (p, o) => ["Do", ["mkdir", p, "", !!o?.recursive]] },
    unlink: { args: p => ["Do", ["unlink", p, "", false]] },
    rmdir: { args: (p, o) => { if (o?.recursive) throw new TypeError("fs.rmdir: only an empty folder can be deleted here"); return ["Do", ["rmdir", p, "", false]]; } },
    rename: { args: (p, to) => ["Do", ["rename", p, place(to, "rename"), false]] },
    copyFile: { args: (p, to) => ["Do", ["copyfile", p, place(to, "copyFile"), false]] },
  };
  const call = {
    Read: [(...a) => host.FileRead(...a), (...a) => host.FileReadLater(...a)], Write: [(...a) => host.FileWrite(...a), (...a) => host.FileWriteLater(...a)], Do: [(...a) => host.FileDo(...a), (...a) => host.FileDoLater(...a)] };
  const fsPromises = {}, fs = { promises: fsPromises };
  for (const [name, { args, result = () => undefined }] of Object.entries(files)) {
    fs[name + "Sync"] = (p, ...a) => { const [to, all] = args(place(p, name), ...a); return result(now(() => call[to][0](...all)), p, ...a); };
    fsPromises[name] = async (p, ...a) => { const trace = new Error().stack, [to, all] = args(place(p, name), ...a); return result(await later(() => call[to][1](...all), trace), p, ...a); };
    fs[name] = () => { throw new TypeError(`fs.${name} with a callback does not exist here. Use fs.${name}Sync(...) or await fs.promises.${name}(...)`); };
  }
  fs.existsSync = p => typeof p === "string" && p !== "" && JSON.parse(host.FileDo("exists", p, "", false));
  fsPromises.access = async p => { await fsPromises.stat(p); };

  const path = {
    sep: "\\", isAbsolute: p => /^([A-Za-z]:)?[\\/]/.test(p),
    normalize: p => {
      const [, root, rest] = /^([\\/]{2}[^\\/]+[\\/]+[^\\/]+[\\/]*|(?:[A-Za-z]:)?[\\/]*)(.*)$/s.exec(p), fixed = /[\\/]$/.test(root) || /^[\\/]{2}/.test(root), out = [];
      for (const s of rest.split(/[\\/]+/)) if (s === "..") { if (out.length && out.at(-1) !== "..") out.pop(); else if (!fixed) out.push(s); } else if (s && s !== ".") out.push(s);
      const head = root.replace(/[\\/]+$/, "").replaceAll("/", "\\") + (fixed ? "\\" : "");
      return head + out.join("\\") + (out.length && /[\\/]$/.test(rest) ? "\\" : "") || ".";
    },
    join: (...parts) => path.normalize(parts.filter(p => p).join("\\")),
    resolve: (...parts) => { let p = ""; for (const x of parts) p = path.isAbsolute(x) ? x : p ? `${p}\\${x}` : x; return host.Full(p || "."); },
    basename: (p, ending) => { const b = /([^\\/]*)[\\/]*$/.exec(p)[1]; return ending && b !== ending && b.endsWith(ending) ? b.slice(0, -ending.length) : b; },
    dirname: p => { const m = /^((?:[A-Za-z]:)?[\\/]*)(.*?)[\\/]*[^\\/]*[\\/]*$/s.exec(p); return m[1] + m[2] || "."; },
    extname: p => /[^.\\/](\.[^.\\/]*)[\\/]*$/.exec(p)?.[1] ?? "",
  };
  const modules = { fs, "fs/promises": fsPromises, path };
  give("require", name => {
    const id = String(name).replace(/^node:/, "");
    if (!Object.hasOwn(modules, id)) throw new Error(`Cannot find module "${name}". Here there is fs, fs/promises and path. For a file of your own, use include("file")`);
    if (id !== "path") host.Allow("files");
    return modules[id];
  });

  // JavaScript's own console writes nowhere in here
  for (const k of ["log", "info", "warn", "error", "debug"]) console[k] = nina.log;
  return { call: async (n, block) => { cur = block; await functions.get(n)(); }, outside: () => { cur = 0; }, runAtEnd: async (id, n, block) => { const key = id + "/" + n, f = atEnd.get(key); atEnd.delete(key); cur = block; await f(); } };
})
