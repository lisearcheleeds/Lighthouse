# Docs check

Checks the documentation. It needs Node.js 18 or later, no packages and no Unity.

```sh
node Tools/DocsCheck/docs-check.js
```

- Links between files, and links to headings, lead somewhere.
- A table of contents has all chapters of its document.
- All packages, their dependencies on each other and the READMEs name the same version.
- Menus that the text names (**Lighthouse > Settings > GenerateSettings**) exist in the code.
- The translations have the same headings and the same code as the English documents. Comments, drawings, texts in quotes
  and language codes may differ.

`Docs/ja/zundamon` is not checked. The exit code is 0 when there are no problems.
