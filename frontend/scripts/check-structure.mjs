// Fails when src/app strays from its structure (ADR 027, the frontend rules' Project structure):
// - core/, shared/ and each feature hold only their own kinds of folders;
// - a component's file is named after its folder, under a feature's pages/ or components/, or
//   shared/components/;
// - a feature never imports another feature, and core/ and shared/ never import a feature;
// - no folder is empty.
// Spartan's generated components (src/app/shared/ui) are left out: they're vendored.
import { readdirSync, readFileSync } from 'node:fs';
import { basename, dirname, join, posix, relative, sep } from 'node:path';

const root = 'src/app';

const allowed = {
  core: [
    'constants',
    'enums',
    'interceptors',
    'providers',
    'router',
    'services',
    'tokens',
    'types',
  ],
  shared: ['components', 'directives', 'pipes', 'testing', 'types', 'ui', 'validators'],
  feature: ['components', 'pages', 'services', 'testing', 'types', 'validators'],
};

/** A path relative to src/app, with forward slashes. */
const appPath = (path) => relative(root, path).split(sep).join('/');

const problems = [];

function* walk(dir) {
  const entries = readdirSync(dir, { withFileTypes: true });
  if (entries.length === 0) {
    problems.push(`${dir}: empty folder; a folder exists once it has a file`);
  }
  for (const entry of entries) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) {
      if (appPath(path) !== 'shared/ui') {
        yield* walk(path);
      }
    } else {
      yield path;
    }
  }
}

function checkFolders(parent, names) {
  for (const entry of readdirSync(join(root, parent), { withFileTypes: true })) {
    if (entry.isDirectory() && !names.includes(entry.name)) {
      problems.push(
        `${root}/${parent}/${entry.name}: not one of ${parent}/'s folders (${names.join(', ')})`,
      );
    }
  }
}

checkFolders('core', allowed.core);
checkFolders('shared', allowed.shared);
for (const feature of readdirSync(join(root, 'features'), { withFileTypes: true })) {
  if (feature.isDirectory()) {
    checkFolders(`features/${feature.name}`, allowed.feature);
  }
}

/** The top area of a path in src/app: 'core', 'shared', 'features/<name>' or '' (the app files). */
function areaOf(path) {
  const [first, second] = path.split('/');
  if (first === 'features') {
    return `features/${second}`;
  }
  return first === 'core' || first === 'shared' ? first : '';
}

const importPattern = /(?:from\s+|import\s*\(\s*)'(\.[^']*)'/g;

for (const path of walk(root)) {
  if (!path.endsWith('.ts')) {
    continue;
  }
  const file = appPath(path);
  const source = readFileSync(path, 'utf8');
  const area = areaOf(file);

  if (/@Component\s*\(/.test(source) && !file.endsWith('.spec.ts') && !file.includes('/testing/')) {
    const folder = basename(dirname(path));
    const inPlace =
      /^features\/[^/]+\/(pages|components)\//.test(file) ||
      file.startsWith('shared/components/') ||
      area === '';
    if (!inPlace) {
      problems.push(
        `${root}/${file}: components go in a feature's pages/ or components/, or shared/components/`,
      );
    } else if (area !== '' && basename(path, '.ts') !== folder) {
      problems.push(
        `${root}/${file}: a component's file is named after its folder (${folder}/${folder}.ts)`,
      );
    }
  }

  for (const match of source.matchAll(importPattern)) {
    const target = posix.normalize(posix.join(posix.dirname(file), match[1]));
    const targetArea = areaOf(target);
    if (!targetArea.startsWith('features/') || targetArea === area) {
      continue;
    }
    if (area.startsWith('features/')) {
      problems.push(
        `${root}/${file}: imports ${targetArea}; features never import each other, so move what both need to shared/ or core/`,
      );
    } else if (area !== '') {
      problems.push(`${root}/${file}: imports ${targetArea}; ${area}/ never imports a feature`);
    }
  }
}

if (problems.length > 0) {
  console.error('Keep the project structure (.github/instructions/frontend.instructions.md):');
  for (const problem of problems) {
    console.error(`  ${problem}`);
  }
  process.exit(1);
}
console.log('Project structure: folders, components and imports in place.');
