#!/usr/bin/env node
// Checks the documentation without Unity. See README.md in this folder.
const fs = require('fs');
const path = require('path');
const { findVersions } = require('../Release/set-version.js');

const ROOT = path.resolve(__dirname, '../..');
const LANGUAGES = ['en', 'ja', 'ko', 'zh'];

const errors = [];

function report(file, line, message) {
  errors.push(`${path.relative(ROOT, file).replace(/\\/g, '/')}:${line}: ${message}`);
}

function findFiles(folder, matches) {
  return fs.readdirSync(folder, { withFileTypes: true }).flatMap((entry) => {
    const file = path.join(folder, entry.name);
    if (entry.isDirectory()) {
      return ['.git', 'Library', 'node_modules'].includes(entry.name) ? [] : findFiles(file, matches);
    }
    return matches(entry.name) ? [file] : [];
  });
}

// The headings, code blocks and links of a Markdown file, with their line numbers.
function parse(file) {
  const document = { file, headings: [], blocks: [], links: [], texts: [] };
  let block = null;
  fs.readFileSync(file, 'utf8').split(/\r?\n/).forEach((text, index) => {
    const line = index + 1;
    const fence = text.match(/^\s*```(\w*)/);
    if (block) {
      if (fence) {
        block = null;
      } else {
        block.lines.push(text);
      }
      return;
    }
    if (fence) {
      block = { line, language: fence[1], lines: [] };
      document.blocks.push(block);
      return;
    }

    const heading = text.match(/^(#{1,6}) (.*)$/);
    if (heading) {
      document.headings.push({ line, level: heading[1].length, text: heading[2] });
    }
    document.texts.push({ line, text });
    for (const link of text.matchAll(/\]\(([^)\s]+)\)/g)) {
      document.links.push({ line, target: link[1] });
    }
  });
  return document;
}

// The anchors that GitHub gives to the headings, in the order of the headings.
function getAnchors(document) {
  const counts = {};
  return document.headings.map(({ text }) => {
    const anchor = text.trim().toLowerCase()
      .replace(/[`*]/g, '')
      .replace(/[^\p{L}\p{M}\p{N}\p{Pc}\- ]/gu, '')
      .replace(/ /g, '-');
    const count = counts[anchor] ?? 0;
    counts[anchor] = count + 1;
    return count === 0 ? anchor : `${anchor}-${count}`;
  });
}

function checkLinks(document) {
  for (const { line, target } of document.links) {
    if (/^[a-z]+:/i.test(target)) {
      continue;
    }

    const [relativePath, anchor] = decodeURIComponent(target).split('#');
    const file = relativePath === '' ? document.file : path.resolve(path.dirname(document.file), relativePath);
    if (!fs.existsSync(file)) {
      report(document.file, line, `The link target does not exist: ${target}`);
    } else if (anchor && file.endsWith('.md') && !getAnchors(parse(file)).includes(anchor)) {
      report(document.file, line, `There is no heading for the link: ${target}`);
    }
  }
}

// A table of contents has all chapters, and all sections of a chapter when it has some of them.
function checkContents(document) {
  const entries = new Set(document.texts
    .map(({ text }) => text.match(/^\s*- \[.*\]\(#(.*)\)$/))
    .filter((match) => match !== null)
    .map((match) => decodeURIComponent(match[1])));
  if (entries.size === 0) {
    return;
  }

  const anchors = getAnchors(document);
  const chapters = [];
  document.headings.forEach((heading, i) => {
    const entry = { ...heading, isListed: entries.has(anchors[i]), sections: [] };
    if (heading.level === 2) {
      chapters.push(entry);
    } else if (heading.level === 3) {
      chapters.at(-1)?.sections.push(entry);
    }
  });

  const contents = chapters.findIndex(({ isListed }) => isListed) - 1;
  for (const chapter of chapters.slice(contents + 1)) {
    const sections = chapter.sections.some(({ isListed }) => isListed) ? chapter.sections : [];
    for (const { line, text, isListed } of [chapter, ...sections]) {
      if (!isListed) {
        report(document.file, line, `The table of contents does not have: ${text}`);
      }
    }
  }
}

// Menus such as **Lighthouse > Settings > GenerateSettings** have to exist in the code.
function checkMenus(document, menus) {
  for (const { line, text } of document.texts) {
    for (const [, menu] of text.matchAll(/\*\*(Lighthouse > [^*]+)\*\*/g)) {
      if (!menus.has(menu.replace(/ > /g, '/'))) {
        report(document.file, line, `There is no menu: ${menu}`);
      }
    }
  }
}

function getMenus() {
  const menus = new Set();
  for (const file of findFiles(path.join(ROOT, 'Client/Assets'), (name) => name.endsWith('.cs'))) {
    for (const [, menu] of fs.readFileSync(file, 'utf8').matchAll(/"(Lighthouse\/(?:[^"\\]|\\.)+)"/g)) {
      menus.add(menu.replace(/\\"/g, '"'));
    }
  }
  return menus;
}

// Code without its comments, which are translated.
function getCode(block) {
  return block.lines
    .map((line) => line.replace(/(^|\s+)\/\/.*$/, '').trimEnd())
    .filter((line) => line !== '' || block.language !== 'csharp');
}

// Texts in quotes may be translated too when they are texts for people, and an example may use the language of the document.
function isTranslated(english, translation) {
  return english.startsWith('"')
    && (/[^\x00-\x7f]/.test(translation) || [english, translation].every((text) => LANGUAGES.includes(text.slice(1, -1))));
}

function isSameCode(english, translation) {
  if (english === undefined || translation === undefined) {
    return english === translation;
  }

  const quoted = /("[^"]*")/;
  const expected = english.split(quoted);
  const actual = translation.split(quoted);
  return expected.length === actual.length
    && expected.every((part, i) => part === actual[i] || isTranslated(part, actual[i]));
}

// The translations have to keep the structure of the English document.
function compare(english, translation) {
  const { file } = translation;
  const count = Math.max(english.headings.length, translation.headings.length);
  for (let i = 0; i < count; i++) {
    const expected = english.headings[i];
    const actual = translation.headings[i];
    if (expected?.level !== actual?.level) {
      report(file, actual?.line ?? 1, `The headings differ from English here (${expected?.text ?? 'no heading'}).`);
      break;
    }
  }

  if (english.blocks.length !== translation.blocks.length) {
    report(file, 1, `${translation.blocks.length} code blocks, English has ${english.blocks.length}.`);
    return;
  }

  english.blocks.forEach((block, i) => {
    const other = translation.blocks[i];
    if (block.language !== other.language) {
      report(file, other.line, `The language of the code block is '${other.language}', English has '${block.language}'.`);
    }
    // Drawings (trees, flows) are translated. Code is not.
    if (!['csharp', 'json', 'tsv', 'sh'].includes(block.language)) {
      return;
    }
    const expected = getCode(block);
    const actual = getCode(other);
    const difference = expected.findIndex((line, j) => !isSameCode(line, actual[j]));
    if (difference >= 0 || expected.length !== actual.length) {
      const at = difference >= 0 ? difference : expected.length;
      report(file, other.line, `The code differs from English (${block.line}): '${(expected[at] ?? '').trim()}' / '${(actual[at] ?? '').trim()}'`);
    }
  });
}

// The packages are released together. The version of the Lighthouse package is the right one.
function checkVersions() {
  const { version } = JSON.parse(fs.readFileSync(path.join(ROOT, 'Client/Assets/Lighthouse/package.json'), 'utf8'));
  for (const place of findVersions().filter((x) => x.version !== version)) {
    report(path.join(ROOT, place.file), place.line, `The version is ${place.version}, but the Lighthouse package has ${version}.`);
  }
}

function getTranslation(file, language) {
  const relativePath = path.relative(ROOT, file).replace(/\\/g, '/');
  return path.join(ROOT, relativePath === 'README.md' ? `README.${language}.md` : relativePath.replace('Docs/en/', `Docs/${language}/`));
}

const ignored = path.join(ROOT, 'Docs/ja/zundamon');
const files = ['CHANGELOG.md', 'README.md', ...LANGUAGES.slice(1).map((language) => `README.${language}.md`)].map((name) => path.join(ROOT, name))
  .concat(findFiles(path.join(ROOT, 'Docs'), (name) => name.endsWith('.md')))
  .concat(findFiles(path.join(ROOT, 'Tools'), (name) => name.endsWith('.md')))
  .concat(findFiles(path.join(ROOT, 'Client/Assets/Lighthouse'), (name) => name.endsWith('.md')))
  .concat(findFiles(path.join(ROOT, 'Client/Assets/LighthouseExtends'), (name) => name.endsWith('.md')))
  .filter((file) => !file.startsWith(ignored));

const menus = getMenus();
for (const file of files) {
  const document = parse(file);
  checkLinks(document);
  checkContents(document);
  checkMenus(document, menus);
}

const englishFiles = [path.join(ROOT, 'README.md'), ...findFiles(path.join(ROOT, 'Docs/en'), (name) => name.endsWith('.md'))];
for (const file of englishFiles) {
  for (const language of LANGUAGES.slice(1)) {
    const translation = getTranslation(file, language);
    if (fs.existsSync(translation)) {
      compare(parse(file), parse(translation));
    } else {
      report(translation, 1, 'The translation does not exist.');
    }
  }
}

checkVersions();

errors.forEach((error) => console.log(error));
console.log(`${files.length} files, ${errors.length} problems`);
process.exitCode = errors.length === 0 ? 0 : 1;
