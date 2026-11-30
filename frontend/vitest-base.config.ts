import { defineConfig } from 'vitest/config';

// Loaded by the Angular unit-test builder (angular.json, runnerConfig). Specs render Spartan's
// components and overlays in jsdom, which takes up to a few seconds for a file's first test
// (TestBed compiles); under a busy machine or a small CI runner that can pass Vitest's 5-second
// default without anything hanging.
export default defineConfig({
  test: {
    testTimeout: 15_000,
  },
});
