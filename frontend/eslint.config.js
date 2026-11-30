// @ts-check
const eslint = require('@eslint/js');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

module.exports = defineConfig([
  // Generated from the OpenAPI document by `npm run api:generate`; never edited by hand.
  { ignores: ['src/app/core/api/api-types.ts'] },
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      tseslint.configs.recommended,
      tseslint.configs.stylistic,
      angular.configs.tsRecommended,
    ],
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
    },
  },
  {
    // API calls belong in a feature's service, never in a component, guard or interceptor.
    files: ['src/**/*.ts'],
    ignores: ['src/**/*service.ts', 'src/**/*.spec.ts'],
    rules: {
      'no-restricted-syntax': [
        'error',
        {
          selector: "CallExpression[callee.name='inject'] > Identifier[name='HttpClient']",
          message:
            'Inject HttpClient only in a feature service (*-service.ts) and call that service instead.',
        },
      ],
    },
  },
  {
    // Spartan's Helm components, copied in by its CLI (ng g @spartan-ng/cli:ui): they keep
    // Spartan's own selectors (hlm, brn) and input aliases, so updates stay a plain re-generate.
    files: ['src/app/shared/ui/**/*.ts'],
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
    },
  },
  {
    files: ['**/*.html'],
    extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
    rules: {},
  },
]);
