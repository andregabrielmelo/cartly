// Fails when a component uses a Tailwind palette color or a `dark:` variant instead of the theme's
// tokens (bg-background, text-muted-foreground, bg-primary, ...). Tokens switch with the `.dark`
// class on <html>, so a screen that only uses them works in light and dark with no extra code.
// Spartan's generated components (src/app/shared/ui) are left out: they're vendored.
import { readdirSync, readFileSync } from 'node:fs';
import { join, relative, sep } from 'node:path';

const root = 'src/app';
const skipped = `${join(root, 'shared', 'ui')}${sep}`;

// Pages still on the old palette classes. Each restyle removes its files from here; when the
// list is empty, delete it.
const notYetRestyled = new Set([
  'features/auth/confirm-email-page/confirm-email-page.html',
  'features/auth/forgot-password-page/forgot-password-page.html',
  'features/auth/login-page/login-page.html',
  'features/auth/register-page/register-page.html',
  'features/auth/resend-confirmation/resend-confirmation.html',
  'features/auth/reset-password-page/reset-password-page.html',
  'features/home/home-page.html',
  'features/invitations/invite-page/invite-page.html',
  'features/profile/profile-page.html',
  'features/shopping-lists/list-detail-page/list-detail-page.html',
  'features/shopping-lists/lists-page/lists-page.html',
  'features/shopping-lists/share-panel/share-panel.html',
  'features/users/users-page.html',
]);

const palette =
  'slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose';
const utility =
  'bg|text|border|ring|fill|stroke|from|to|via|outline|divide|placeholder|accent|decoration|shadow';
const forbidden = new RegExp(
  `\\b(?:${utility})-(?:${palette})-\\d{2,3}\\b|\\bdark:[\\w\\[\\-!]`,
  'g',
);

function* files(dir) {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) {
      if (!`${path}${sep}`.startsWith(skipped)) {
        yield* files(path);
      }
    } else if (/\.(ts|html)$/.test(entry.name) && !entry.name.endsWith('.spec.ts')) {
      yield path;
    }
  }
}

const problems = [];
for (const path of files(root)) {
  const name = relative(root, path).split(sep).join('/');
  if (notYetRestyled.has(name)) {
    continue;
  }
  readFileSync(path, 'utf8')
    .split('\n')
    .forEach((line, index) => {
      for (const match of line.matchAll(forbidden)) {
        problems.push(`${root}/${name}:${index + 1}: ${match[0]}`);
      }
    });
}

if (problems.length > 0) {
  console.error('Use the theme tokens, not palette colors or dark: variants:');
  for (const problem of problems) {
    console.error(`  ${problem}`);
  }
  process.exit(1);
}
console.log('Theme tokens: no palette colors or dark: variants.');
