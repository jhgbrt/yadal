// The CodeMirror 6 API the playground uses (Net.Code.ADONet.Playground/wwwroot/js/editor.js), bundled by build.mjs into
// one ES module. Add an export here when the playground needs more.
export { EditorState } from "@codemirror/state";
export {
  EditorView, keymap, lineNumbers, highlightActiveLine, highlightActiveLineGutter, highlightSpecialChars,
  drawSelection, dropCursor, rectangularSelection, crosshairCursor,
} from "@codemirror/view";
export { defaultKeymap, history, historyKeymap, indentWithTab } from "@codemirror/commands";
export { searchKeymap, highlightSelectionMatches } from "@codemirror/search";
export { closeBrackets, closeBracketsKeymap } from "@codemirror/autocomplete";
export { lintKeymap, lintGutter, setDiagnostics } from "@codemirror/lint";
export { StreamLanguage, syntaxHighlighting, indentOnInput, bracketMatching, foldKeymap } from "@codemirror/language";
export { classHighlighter } from "@lezer/highlight";
// C# from the legacy modes: a stream tokenizer, enough for highlighting (no Lezer grammar exists for C#).
export { csharp } from "@codemirror/legacy-modes/mode/clike";
