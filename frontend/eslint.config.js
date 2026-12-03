// @ts-check
const eslint = require('@eslint/js');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

module.exports = defineConfig([
  // Generated from the OpenAPI document by `npm run api:generate`; never edited by hand.
  { ignores: ['src/app/core/types/api-types.ts'] },
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      // Type-aware: the rules read TypeScript's types (floating promises, `any` leaks,
      // conditions that are always true). Every linted file must be in a tsconfig.
      tseslint.configs.strictTypeChecked,
      tseslint.configs.stylisticTypeChecked,
      angular.configs.tsRecommended,
    ],
    languageOptions: {
      parserOptions: {
        projectService: true,
        tsconfigRootDir: __dirname,
      },
    },
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        {
          type: 'attribute',
          prefix: 'app',
          style: 'camelCase',
        },
      ],
      '@angular-eslint/component-selector': [
        'error',
        {
          type: 'element',
          prefix: 'app',
          style: 'kebab-case',
        },
      ],
      // A component's HTML lives in a .html next to it (templateUrl), never inline.
      '@angular-eslint/component-max-inline-declarations': ['error', { template: 0 }],
      // The signal-based APIs the app uses: input(), model(), output(), viewChild().
      '@angular-eslint/prefer-signals': 'error',
      '@angular-eslint/prefer-output-emitter-ref': 'error',
      '@angular-eslint/prefer-output-readonly': 'error',
      '@angular-eslint/no-async-lifecycle-method': 'error',

      // Type-only imports say so (`import type`); `eslint --fix` writes them.
      '@typescript-eslint/consistent-type-imports': 'error',
      // A switch over a union handles every member, so a new one can't be missed.
      '@typescript-eslint/switch-exhaustiveness-check': 'error',

      // strictTypeChecked, tuned for Angular:
      // components and directives are decorated classes, often with no members (the layouts).
      '@typescript-eslint/no-extraneous-class': ['error', { allowWithDecorator: true }],
      // Navigation is fire-and-forget: the router handles its own failures.
      '@typescript-eslint/no-floating-promises': [
        'error',
        {
          allowForKnownSafeCalls: [
            { from: 'package', name: ['navigate', 'navigateByUrl'], package: '@angular/router' },
          ],
        },
      ],
      // Numbers in template strings (`${count} people`, `/users/${id}`) are intended.
      '@typescript-eslint/restrict-template-expressions': ['error', { allowNumber: true }],
      // Keeps the callback idiom `error: (error) => this.failed(error)`.
      '@typescript-eslint/no-confusing-void-expression': ['error', { ignoreArrowShorthand: true }],
      // HttpClient types a response without a body as void: post<void>, Observable<void>.
      '@typescript-eslint/no-invalid-void-type': 'off',
    },
  },
  {
    // Specs look elements up and fail when they're missing: `dialog('New list')!` is the idiom;
    // `expect(service.method)` reads a mock's method without calling it; and Vitest types its
    // asymmetric matchers (`expect.any(String)`, `expect.stringMatching(…)`) as any.
    files: ['src/**/*.spec.ts', 'src/app/**/testing/**/*.ts'],
    rules: {
      '@typescript-eslint/no-non-null-assertion': 'off',
      '@typescript-eslint/unbound-method': 'off',
      '@typescript-eslint/no-unsafe-assignment': 'off',
    },
  },
  {
    // API calls belong in a feature's service, never in a component, guard or interceptor.
    files: ['src/**/*.ts'],
    ignores: ['src/**/*service.ts', 'src/**/*.spec.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          paths: [
            {
              name: '@angular/common/http',
              importNames: ['HttpClient'],
              message:
                'Use HttpClient only in a feature service (*-service.ts) and call that service instead.',
            },
          ],
        },
      ],
    },
  },
  {
    // Spartan's Helm components, copied in by its CLI (ng g @spartan-ng/cli:ui): they keep
    // Spartan's own selectors (hlm, brn) and input aliases, so updates stay a plain re-generate.
    files: ['src/app/shared/ui/**/*.ts'],
    extends: [tseslint.configs.disableTypeChecked],
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        { type: 'attribute', prefix: ['hlm', 'brn'], style: 'camelCase' },
      ],
      '@angular-eslint/component-selector': [
        'error',
        { type: 'element', prefix: ['hlm', 'brn'], style: 'kebab-case' },
      ],
      '@angular-eslint/no-input-rename': 'off',
      '@typescript-eslint/consistent-type-definitions': 'off',
      // The CLI writes their templates inline.
      '@angular-eslint/component-max-inline-declarations': 'off',
      // Rules beyond the template's own, which the generated code needn't follow.
      '@typescript-eslint/consistent-type-imports': 'off',
      '@typescript-eslint/no-extraneous-class': 'off',
      '@typescript-eslint/no-non-null-assertion': 'off',
      '@angular-eslint/prefer-signals': 'off',
      '@angular-eslint/prefer-output-emitter-ref': 'off',
    },
  },
  {
    files: ['**/*.html'],
    extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
    rules: {
      '@angular-eslint/template/prefer-self-closing-tags': 'error',
      '@angular-eslint/template/no-positive-tabindex': 'error',
      '@angular-eslint/template/no-duplicate-attributes': 'error',
    },
  },
]);
