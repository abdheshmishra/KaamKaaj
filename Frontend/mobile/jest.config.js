// jest-expo's settings. The icon package's React Native build is ES modules (.mjs); tests use its CommonJS build.
module.exports = {
  preset: 'jest-expo',
  testMatch: ['**/*.test.ts?(x)'],
  setupFilesAfterEnv: ['<rootDir>/src/test/setup.ts'],
  moduleNameMapper: { '^lucide-react-native$': '<rootDir>/node_modules/lucide-react-native/dist/cjs/lucide-react-native.js' },
}
