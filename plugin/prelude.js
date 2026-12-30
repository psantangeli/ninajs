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
    planetariumTarget: async () => JSON.parse(await track(host.Planetarium(), new Error().stack)),
    ...devices,
    switchValue: name => read(host.SwitchValue(String(name))),
    // The last light frame, once NINA has analysed and saved it, and all of them
    lastImage: async () => read(await track(host.LastImage(cur), new Error().stack)),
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
  // JavaScript's own console writes nowhere in here
  for (const k of ["log", "info", "warn", "error", "debug"]) console[k] = nina.log;
  return { call: async (n, block) => { cur = block; await functions.get(n)(); }, outside: () => { cur = 0; }, runAtEnd: async (id, n, block) => { const key = id + "/" + n, f = atEnd.get(key); atEnd.delete(key); cur = block; await f(); } };
})
