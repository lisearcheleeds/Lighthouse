#!/usr/bin/env node
// Makes the .unitypackage files of a release: one for every package, and one with all of them.
// See README.md in this folder.
//
// usage: node Tools/Release/unitypackages.js <output folder> [revision]     (default revision: HEAD)
//
// The files come from the commit, not from the working tree. The same commit always gives the same files.

const { execFileSync, spawnSync } = require('child_process');
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const PROJECT = 'Client/';
const MAIN_PACKAGE = 'Assets/Lighthouse';
const EXTENSIONS = 'Assets/LighthouseExtends';

const repository = path.resolve(__dirname, '../..');
const [output, revision = 'HEAD'] = process.argv.slice(2);
if (!output) {
  console.error('usage: node Tools/Release/unitypackages.js <output folder> [revision]');
  process.exit(2);
}

const commit = git(['rev-parse', '--verify', `${revision}^{commit}`]).toString().trim();
const time = Number(git(['show', '-s', '--format=%ct', commit]).toString());
const files = readFiles(commit);

// name of the .unitypackage -> folder in the project
const packages = { Lighthouse: MAIN_PACKAGE };
for (const file of files.keys()) {
  const match = file.match(/^Assets\/LighthouseExtends\/([^/]+)\/package\.json$/);
  if (match) {
    packages[`LighthouseExtends${match[1]}`] = `${EXTENSIONS}/${match[1]}`;
  }
}

fs.mkdirSync(output, { recursive: true });
for (const [name, folder] of Object.entries(packages)) {
  write(name, [folder]);
}

write('LighthouseAll', Object.values(packages));

function git(args) {
  return execFileSync('git', args, { cwd: repository, maxBuffer: 1 << 30 });
}

// All files of the packages in the commit, with their paths in the Unity project.
function readFiles(commit) {
  const entries = git(['ls-tree', '-r', '-z', commit, '--', PROJECT + 'Assets']).toString().split('\0').filter(Boolean)
    .map((line) => line.match(/^\d+ blob (\w+)\t(.+)$/))
    .filter((match) => match && isInPackage(match[2].slice(PROJECT.length)));
  const batch = spawnSync('git', ['cat-file', '--batch'], { cwd: repository, maxBuffer: 1 << 30, input: entries.map((match) => match[1] + '\n').join('') });
  if (batch.status !== 0) {
    throw new Error(`git cat-file failed: ${batch.stderr}`);
  }

  const result = new Map();
  let position = 0;
  for (const [, , file] of entries) {
    const headerEnd = batch.stdout.indexOf(10, position);
    const size = Number(batch.stdout.toString('latin1', position, headerEnd).split(' ')[2]);
    result.set(file.slice(PROJECT.length), batch.stdout.subarray(headerEnd + 1, headerEnd + 1 + size));
    position = headerEnd + 1 + size + 1;
  }

  return result;
}

// The tests need the Test Framework, and only the project of Lighthouse runs them.
function isInPackage(file) {
  return !/\/Tests(\.meta$|\/)/.test(file) && [MAIN_PACKAGE, EXTENSIONS].some((folder) => file === folder + '.meta' || file.startsWith(folder + '/'));
}

// A .unitypackage is a tar.gz with one folder for every asset. The folder has the name of the GUID and contains
// the path in the project ("pathname"), the .meta file ("asset.meta") and the file itself ("asset", not for folders).
function write(name, folders) {
  const assets = new Map();
  for (const folder of folders) {
    const inside = [...files.keys()].filter((file) => file.startsWith(folder + '/') && !file.endsWith('.meta'));
    for (const file of inside) {
      for (let current = file; current !== 'Assets'; current = path.posix.dirname(current)) {
        assets.set(getGuid(current), current);
      }
    }
  }

  const chunks = [];
  for (const [guid, assetPath] of [...assets].sort(([a], [b]) => a < b ? -1 : 1)) {
    chunks.push(tarHeader(`${guid}/`, null));
    if (files.has(assetPath)) {
      chunks.push(...tarFile(`${guid}/asset`, files.get(assetPath)));
    }

    chunks.push(...tarFile(`${guid}/asset.meta`, files.get(assetPath + '.meta')));
    chunks.push(...tarFile(`${guid}/pathname`, Buffer.from(assetPath)));
  }

  chunks.push(Buffer.alloc(1024));
  const target = path.join(output, `${name}.unitypackage`);
  fs.writeFileSync(target, zlib.gzipSync(Buffer.concat(chunks), { level: 9 }));
  console.log(`${target}: ${assets.size} assets`);
}

function getGuid(assetPath) {
  const meta = files.get(assetPath + '.meta');
  const match = meta && meta.toString().match(/^guid: ([0-9a-f]{32})\r?$/m);
  if (!match) {
    throw new Error(`${assetPath} has no .meta file with a GUID.`);
  }

  return match[1];
}

function tarFile(name, content) {
  return [tarHeader(name, content), content, Buffer.alloc((512 - content.length % 512) % 512)];
}

function tarHeader(name, content) {
  const header = Buffer.alloc(512);
  const octal = (value, offset, length) => header.write(value.toString(8).padStart(length - 1, '0') + '\0', offset, 'latin1');
  header.write(name, 0, 'latin1');
  octal(content ? 0o644 : 0o755, 100, 8);
  octal(0, 108, 8);
  octal(0, 116, 8);
  octal(content ? content.length : 0, 124, 12);
  octal(time, 136, 12);
  header.write('        ', 148, 'latin1');
  header.write(content ? '0' : '5', 156, 'latin1');
  header.write('ustar\x0000', 257, 'latin1');
  header.write(header.reduce((sum, byte) => sum + byte, 0).toString(8).padStart(6, '0') + '\0 ', 148, 'latin1');
  return header;
}
