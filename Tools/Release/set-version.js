#!/usr/bin/env node
// Writes a version into every place that names the version of Lighthouse: the package.json files and the READMEs.
// Tools/DocsCheck uses findVersions to check that all of them name the same one.
//
// usage: node Tools/Release/set-version.js <version>

const fs = require('fs');
const path = require('path');

const repository = path.resolve(__dirname, '../..');
const assets = path.join(repository, 'Client/Assets');

// Only places that belong to Lighthouse: another library can have the same version.
const PLACES = [
  /(?<="version": ")\d+\.\d+\.\d+[^"]*(?=")/g,
  /(?<="com\.lisearcheleeds\.[^"]+": *")\d+\.\d+\.\d+[^"]*(?=")/g,
  /(?<=Lighthouse\.git\?path=[^"#\s]+#v)\d+\.\d+\.\d+[^"\s]*(?=")/g,
  /(?<=badge\/version-)\d+\.\d+\.\d+(?=-)/g,
  /(?<=\*\*Version:\*\* )\d+\.\d+\.\d+/g,
  /(?<=\| lighthouse[^|]*\| >= )\d+\.\d+\.\d+/g,
  /(?<=^[^`|]*\*\*)\d+\.\d+\.\d+(?=\*\*)/gm
];

function getFiles() {
  const folders = [path.join(assets, 'Lighthouse')];
  for (const name of fs.readdirSync(path.join(assets, 'LighthouseExtends'))) {
    if (!name.endsWith('.meta')) {
      folders.push(path.join(assets, 'LighthouseExtends', name));
    }
  }

  return [
    ...folders.flatMap((folder) => [path.join(folder, 'package.json'), path.join(folder, 'README.md')]),
    ...fs.readdirSync(repository).filter((name) => /^README(\.\w+)?\.md$/.test(name)).map((name) => path.join(repository, name))
  ];
}

// [{ file, line, version }] of all places
function findVersions() {
  return getFiles().flatMap((file) => {
    const text = fs.readFileSync(file, 'utf8');
    return PLACES.flatMap((place) => [...text.matchAll(place)]).map((match) => ({
      file: path.relative(repository, file).replace(/\\/g, '/'),
      line: text.slice(0, match.index).split('\n').length,
      version: match[0]
    }));
  });
}

function setVersion(version) {
  for (const file of getFiles()) {
    const text = fs.readFileSync(file, 'utf8');
    const newText = PLACES.reduce((result, place) => result.replace(place, version), text);
    if (newText === text) {
      console.log(`${path.relative(repository, file)}: not changed`);
    } else {
      fs.writeFileSync(file, newText);
    }
  }
}

module.exports = { findVersions };

if (require.main === module) {
  const version = process.argv[2];
  if (!/^\d+\.\d+\.\d+(-[\w.]+)?$/.test(version || '')) {
    console.error('usage: node Tools/Release/set-version.js <version>');
    process.exit(2);
  }

  setVersion(version);
  console.log(`${findVersions().length} places in ${getFiles().length} files name ${version}.`);
}
