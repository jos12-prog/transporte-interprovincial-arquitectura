const DefaultSequencer = require('@jest/test-sequencer').default;

class IdentityAccessLastSequencer extends DefaultSequencer {
  sort(tests) {
    const ordered = super.sort(tests);
    const identityTests = ordered.filter(test => test.path.endsWith('identity-access.test.ts'));
    const otherTests = ordered.filter(test => !test.path.endsWith('identity-access.test.ts'));
    return [...otherTests, ...identityTests];
  }
}

module.exports = IdentityAccessLastSequencer;
