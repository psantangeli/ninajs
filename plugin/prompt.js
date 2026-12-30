// What the panel's command prompt needs besides prelude.js: commands that share their variables, results as text, and completion.
//   read      turns what was typed into code to run, or says that it is not finished yet or has a syntax error
//   show      the result as text
//   complete  what could follow the text before the cursor
((acorn, elements) => {
  const parser = acorn.exports, options = { ecmaVersion: "latest", sourceType: "script", allowAwaitOutsideFunction: true, allowHashBang: false };
  const own = Object.prototype.hasOwnProperty;
  // The names that included files declared with const, let or class. They belong to the file, so a command cannot declare them again.
  const lexical = new Map();
  const names = pattern => {
    switch (pattern?.type) {
      case "Identifier": return [pattern.name];
      case "ObjectPattern": return pattern.properties.flatMap(p => names(p.value ?? p.argument));
      case "ArrayPattern": return pattern.elements.flatMap(names);
      case "AssignmentPattern": return names(pattern.left);
      case "RestElement": return names(pattern.argument);
      default: return [];
    }
  };
  const declared = d => d.declarations.flatMap(v => names(v.id));

  // Everything declared at the top of a command becomes a property of the global object, so that it can be declared again
  const rewrite = source => {
    const tree = parser.parse(source, options), edits = [], found = [], heads = [];
    const put = (from, to, text) => edits.push([from, to, text]);
    const assign = (d, inFor) => {
      found.push(...declared(d));
      if (inFor === "each") return put(d.start, d.declarations[0].start, "");
      put(d.start, d.declarations[0].start, inFor ? "" : "void (");
      let some = false;
      for (const v of d.declarations) { if (v.init || d.kind !== "var") some = true; if (!v.init && d.kind !== "var") put(v.end, v.end, " = undefined"); }
      if (!inFor) put(source[d.end - 1] === ";" ? d.end - 1 : d.end, source[d.end - 1] === ";" ? d.end - 1 : d.end, ")");
    };
    // var belongs to the whole command, also from inside a block or a loop
    const inner = (node, parent) => {
      if (!node || typeof node !== "object") return;
      if (Array.isArray(node)) { for (const n of node) inner(n, parent); return; }
      if (typeof node.type !== "string" || /Function|^Class/.test(node.type)) return;
      if (node.type === "VariableDeclaration" && node.kind === "var") assign(node, parent?.type === "ForStatement" && parent.init === node ? "for" : /^For(In|Of)/.test(parent?.type) && parent.left === node ? "each" : "");
      for (const key in node) if (key !== "type") inner(node[key], node);
    };
    tree.body.forEach((s, i) => {
      if (s.type === "VariableDeclaration") { assign(s, ""); return; }
      if (s.type === "FunctionDeclaration") { found.push(s.id.name); heads.push(`globalThis.${s.id.name} = ${s.id.name}; `); return; }
      if (s.type === "ClassDeclaration") { found.push(s.id.name); put(s.start, s.start, s.id.name + " = "); put(s.end, s.end, ";"); return; }
      if (s.type === "ExpressionStatement" && i === tree.body.length - 1) {
        const end = source[s.end - 1] === ";" ? s.end - 1 : s.end;
        put(s.start, s.start, "return ("); put(end, end, ")"); return;
      }
      inner(s, null);
    });
    let code = "", at = 0;
    edits.map((e, i) => [...e, i]).sort((a, b) => a[0] - b[0] || a[3] - b[3]).forEach(([from, to, text]) => { code += source.slice(at, from) + text; at = to; });
    // A call that gives nothing back says nothing. Anything else that is undefined says so.
    const last = tree.body.at(-1), e = last?.type === "ExpressionStatement" ? last.expression.type === "AwaitExpression" ? last.expression.argument : last.expression : null;
    return { tell: !!e && e.type !== "CallExpression", code: `(async () => { ${heads.join("")}${code}${source.slice(at)}\n})()`, names: [...new Set(found)] };
  };

  const read = source => {
    let made;
    try {
      // { a: 1 } is an object here, not a block, as in a browser
      if (/^\s*\{/.test(source) && !/;\s*$/.test(source)) try { made = rewrite(`(${source})`); } catch { }
      made ??= rewrite(source);
    } catch (e) {
      if (!(e instanceof SyntaxError) || e.pos === undefined) throw e;
      if (e.pos >= source.trimEnd().length || /^Unterminated (template|comment)/.test(e.message)) return JSON.stringify({ more: true, error: said(e, source) });
      return JSON.stringify({ error: said(e, source) });
    }
    for (const n of made.names) {
      if (n === "nina" || n === "include") return JSON.stringify({ error: `SyntaxError: ${n} is part of the plugin. Choose another name` });
      if (lexical.has(n)) return JSON.stringify({ error: `SyntaxError: ${n} is already declared in ${lexical.get(n)}. Choose another name, or press Reset to start without that file` });
    }
    return JSON.stringify(made);
  };
  const said = (e, source) => {
    const text = e.message.replace(/ \(\d+:\d+\)$/, "");
    if (/'import' and 'export'/.test(text)) return "SyntaxError: import and export do not work at the prompt. Use include(\"file\"), or require(\"fs\") for a module";
    return `SyntaxError: ${text}` + (source.includes("\n") ? ` (line ${e.loc.line})` : "");
  };

  // --- Results

  const word = /^[A-Za-z_$][\w$]*$/;
  const known = new Map([[elements, "nina"], [elements.triggers, "nina.triggers"], [elements.conditions, "nina.conditions"], [elements.when, "nina.when"]]);
  const devices = new Set(Object.values(elements).filter(v => typeof v === "object" && !known.has(v))); // nina.camera and the like
  const text = (v, depth, above) => {
    switch (typeof v) {
      case "string": return JSON.stringify(v);
      case "bigint": return v + "n";
      case "symbol": return v.toString();
      case "function": return /^class\b/.test(Function.prototype.toString.call(v)) ? `class ${v.name}` : `ƒ ${v.name}()`;
      case "object": break;
      default: return Object.is(v, -0) ? "-0" : String(v);
    }
    if (v === null) return "null";
    if (known.has(v)) return `${known.get(v)}  (type ${known.get(v)}. and press Tab to see what it has)`;
    if (devices.has(v)) { const now = v.toJSON(); return Object.keys(now).length > 1 ? text(now, depth, above) : "{ Connected: false }"; }
    if (above.includes(v)) return "[circular]";
    if (v instanceof Error) return String(v.stack ?? v).split("\n")[0];
    if (v instanceof Date) return isNaN(v) ? "Invalid Date" : `${v.toISOString()}  (${v.toLocaleString()})`;
    if (v instanceof RegExp) return String(v);
    if (v instanceof Promise) return "Promise";
    const type = Object.getPrototypeOf(v)?.constructor?.name ?? "", list = Array.isArray(v) || ArrayBuffer.isView(v) && !(v instanceof DataView), next = [...above, v];
    const label = type === "Object" || type === "Array" || type === "" ? "" : type + " ";
    if (depth === 0) return list ? `[… ${v.length}]` : label + "{…}";
    const parts = []; let more = 0;
    const each = (all, f) => { for (const x of all) if (parts.length < 100) parts.push(f(x)); else more++; };
    if (list) each(Array.from(v), x => text(x, depth - 1, next));
    else if (v instanceof Map) each(v, ([k, x]) => `${text(k, depth - 1, next)} => ${text(x, depth - 1, next)}`);
    else if (v instanceof Set) each(v, x => text(x, depth - 1, next));
    else each(Object.keys(v), k => { const p = Object.getOwnPropertyDescriptor(v, k); return `${word.test(k) ? k : JSON.stringify(k)}: ${p && "value" in p ? text(p.value, depth - 1, next) : "(getter)"}`; });
    if (more) parts.push(`… ${more} more`);
    const [open, close] = list ? ["[", "]"] : ["{", "}"];
    if (!parts.length) return label + open + close;
    const line = label + open + (list ? "" : " ") + parts.join(", ") + (list ? "" : " ") + close;
    if (list && line.length > 90 && parts.every(p => p.length <= 14)) {
      const rows = [""]; for (const p of parts) { if (rows.at(-1).length + p.length > 84) rows.push(""); rows[rows.length - 1] += p + ", "; }
      return `${label}[\n  ${rows.map(r => r.trimEnd()).join("\n  ").replace(/,$/, "")}\n]`;
    }
    return line.length <= 90 && !line.includes("\n") ? line : `${label}${open}\n${parts.map(p => "  " + p.replaceAll("\n", "\n  ")).join(",\n")}\n${close}`;
  };
  const show = (v, tell) => {
    globalThis.$_ = v;
    if (v === undefined) return tell ? "undefined" : "";
    const s = text(v, 4, []); return s.length > 8000 ? s.slice(0, 8000) + "…" : s;
  };
  // Only what a script prints. JavaScript's own console writes nowhere in here.
  const print = (...a) => elements.log(a.map(x => typeof x === "string" ? x : text(x, 4, [])).join(" "));
  for (const k of ["log", "info", "warn", "error", "debug"]) console[k] = print;

  // --- Completion

  let all; const kinds = { nina: "instruction", "nina.triggers": "trigger", "nina.conditions": "condition", "nina.when": "condition" };
  const list = kind => (all ??= elements.list()).filter(e => e.kind === kind);
  const base = new Set(Object.getOwnPropertyNames(globalThis)); // JavaScript's own names come last
  const step = (o, name) => { for (let p = Object(o); p; p = Object.getPrototypeOf(p)) { const d = Object.getOwnPropertyDescriptor(p, name); if (d) return "value" in d ? d.value : undefined; } };
  const complete = before => {
    const give = (typed, options) => {
      const low = typed.toLowerCase(), unique = [...new Set(options)].filter(o => o !== typed && !/^\d/.test(o));
      const start = unique.filter(o => o.toLowerCase().startsWith(low)), within = low.length > 1 ? unique.filter(o => !start.includes(o) && o.toLowerCase().includes(low)) : [];
      return JSON.stringify({ from: before.length - typed.length, options: [...start, ...within].slice(0, 300) });
    };
    let m;
    if (m = /\binclude\(\s*["'`]([^"'`]*)$/.exec(before)) return JSON.stringify({ from: before.length - m[1].length, files: m[1] });
    if (m = /\bswitchValue\(\s*(["'`])((?:(?!\1).)*)$/.exec(before)) return JSON.stringify({ from: before.length - m[2].length, values: m[2] });
    if (m = /\bSwitch\s*:\s*(["'`])((?:(?!\1).)*)$/.exec(before)) return JSON.stringify({ from: before.length - m[2].length, switches: m[2] });
    // The settings of an instruction, trigger or condition
    if (m = /\b(nina(?:\.(?:triggers|conditions|when))?)\.(\w+)\(\s*\{([^{}()]*)$/.exec(before)) {
      const last = /(?:^|,)\s*([\w$]*)$/.exec(m[3]), e = last && list(kinds[m[1]]).find(x => x.name === m[2]);
      if (e) return give(last[1], e.settings.filter(s => !new RegExp(`\\b${s}\\s*:`).test(m[3])).map(s => s + ": "));
      if (last) return give(last[1], []);
    }
    if (/^(?:[^"'`]|"[^"]*"|'[^']*'|`[^`]*`)*["'`][^"'`]*$/.test(before)) return give("", []); // in a string
    if (m = /((?:[A-Za-z_$][\w$]*\.)+)([\w$]*)$/.exec(before)) {
      const path = m[1].slice(0, -1), parts = path.split(".");
      if (own.call(kinds, path)) return give(m[2], [...Object.keys(path.split(".").reduce((o, k) => o[k], globalThis)).sort(), ...list(kinds[path]).map(e => e.name).sort()]);
      let o; try { o = own.call(globalThis, parts[0]) && !lexical.has(parts[0]) ? step(globalThis, parts[0]) : lexical.has(parts[0]) ? (0, eval)(parts[0]) : undefined; } catch { }
      for (const k of parts.slice(1)) { const next = o == null ? undefined : step(o, k); o = known.has(o) && !devices.has(next) ? undefined : next; }
      if (o == null) return give(m[2], []);
      const found = [];
      for (let p = Object(o); p && p !== Object.prototype && p !== Function.prototype && found.length < 300; p = Object.getPrototypeOf(p)) found.push(...Object.getOwnPropertyNames(p).filter(k => k !== "constructor" && word.test(k)).sort());
      return give(m[2], found);
    }
    m = /[\w$]*$/.exec(before); if (/[.\w$]$/.test(before.slice(0, m.index)) || !m[0]) return give("", []);
    const mine = Object.getOwnPropertyNames(globalThis);
    return give(m[0], ["nina", "include", ...lexical.keys(), ...mine.filter(k => !base.has(k)).sort(), "await", "const", "function", ...mine.filter(k => base.has(k)).sort()]);
  };

  return {
    read, show, complete,
    begin: json => { for (const n of JSON.parse(json)) if (!own.call(globalThis, n)) globalThis[n] = undefined; },
    included: (code, file) => {
      let tree; try { tree = parser.parse(code, { ...options, allowAwaitOutsideFunction: false }); } catch { return; }
      for (const s of tree.body) for (const n of s.type === "VariableDeclaration" && s.kind !== "var" ? declared(s) : s.type === "ClassDeclaration" ? [s.id.name] : []) lexical.set(n, file);
    },
  };
})
