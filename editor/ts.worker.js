// Monaco's TypeScript worker, which also finds calls that the script does not wait for. It knows from the types which calls those are.
import { initialize, ts as services, TypeScriptWorker } from "monaco-editor/languages/features/typescript/ts.worker.js";

const ts = services.typescript;

class Worker extends TypeScriptWorker {
  /** Each place where await is missing: what to mark, what to say, and where to add what, if that is enough to correct it. */
  async missingAwait(fileName) {
    const program = this._languageService.getProgram(), file = program?.getSourceFile(fileName); if (!file) return [];
    const checker = program.getTypeChecker(), found = [], K = ts.SyntaxKind;
    const isPromise = type => type.isUnion() ? type.types.some(isPromise) : !(type.flags & ts.TypeFlags.Any) && !!checker.getPropertyOfType(type, "then") && !!checker.getPropertyOfType(type, "catch");
    const bare = e => { while (ts.isParenthesizedExpression(e)) e = e.expression; return e; };
    const starts = e => { e = bare(e); return ts.isCallExpression(e) && isPromise(checker.getTypeAtLocation(e)) ? e : null; };
    const onEach = f => { let at = f; while (ts.isParenthesizedExpression(at.parent)) at = at.parent; const c = at.parent; return ts.isCallExpression(c) && c.arguments[0] === at && ts.isPropertyAccessExpression(c.expression) && c.expression.name.text === "forEach" ? c.expression.name : null; };
    const isAsync = f => !!f.modifiers?.some(m => m.kind === K.AsyncKeyword);
    const around = n => { do n = n.parent; while (n && !ts.isFunctionLike(n) && !ts.isClassStaticBlockDeclaration(n)); return n; };
    /** Where async goes to make the function async, or -1 if it cannot be. */
    const asyncAt = f => f.asteriskToken ? -1 : ts.isMethodDeclaration(f) ? f.name.getStart(file) : ts.isArrowFunction(f) || ts.isFunctionExpression(f) ? f.getStart(file) : ts.isFunctionDeclaration(f) ? f.getChildren(file).find(c => c.kind === K.FunctionKeyword).getStart(file) : -1;
    const loop = "forEach does not wait for its function. Use for (const x of list) { ... } with await inside.";

    const mark = (call, why) => {
      const callee = call.expression.getText(file), name = /^[\w$.]{1,60}$/.test(callee) ? callee : ts.isPropertyAccessExpression(call.expression) ? call.expression.name.text : "this call";
      const from = call.getStart(file), to = call.expression.end, f = around(call);
      if (f && onEach(f)) return found.push({ from, to, message: loop, edits: [] });
      const outer = f && !isAsync(f) ? asyncAt(f) : null;
      found.push({ from, to, message: `Put await before ${name}, or ${why}${outer === null ? "" : " The function around it must then be async."}`, edits: outer === -1 ? [] : [{ at: from, text: "await " }, ...outer === null ? [] : [{ at: outer, text: "async " }]] });
    };
    /** An expression whose result nobody uses. */
    const unused = e => {
      e = bare(e);
      if (ts.isConditionalExpression(e)) { unused(e.whenTrue); unused(e.whenFalse); }
      else if (ts.isBinaryExpression(e)) { const o = e.operatorToken.kind; if (o === K.CommaToken) unused(e.left); if ([K.CommaToken, K.AmpersandAmpersandToken, K.BarBarToken, K.QuestionQuestionToken].includes(o)) unused(e.right); }
      else if (starts(e)) {
        // A script that handles the outcome itself does so on purpose
        const p = ts.isPropertyAccessExpression(e.expression) ? e.expression.name.text : "";
        if (!(p === "catch" || p === "then" && e.arguments.length > 1)) mark(e, "the script will not wait for it.");
      }
    };
    /** An expression that is only asked if it is true. */
    const asked = e => { const call = e && starts(e); if (call) mark(call, "this is always true."); };
    const visit = n => {
      if (ts.isExpressionStatement(n)) unused(n.expression);
      else if (ts.isIfStatement(n) || ts.isWhileStatement(n) || ts.isDoStatement(n)) asked(n.expression);
      else if (ts.isForStatement(n) || ts.isConditionalExpression(n)) asked(n.condition);
      else if (ts.isPrefixUnaryExpression(n) && n.operator === K.ExclamationToken) asked(n.operand);
      else if (ts.isBinaryExpression(n) && [K.AmpersandAmpersandToken, K.BarBarToken].includes(n.operatorToken.kind)) asked(n.left);
      else if ((ts.isArrowFunction(n) || ts.isFunctionExpression(n)) && (isAsync(n) || !ts.isBlock(n.body) && starts(n.body))) { const each = onEach(n); if (each) found.push({ from: each.getStart(file), to: each.end, message: loop, edits: [] }); }
      ts.forEachChild(n, visit);
    };
    visit(file);
    return found;
  }
}
self.onmessage = () => initialize((ctx, data) => new Worker(ctx, data));
