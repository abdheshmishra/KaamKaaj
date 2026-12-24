// The Android release-signing plugin (step 11.6, D-129), run on the same blocks `expo prebuild` writes.
// eslint-disable-next-line @typescript-eslint/no-require-imports
const { addReleaseSigning } = require('../../plugins/with-release-signing.js') as {
  addReleaseSigning: (gradle: string) => string
}

const generated = `android {
    signingConfigs {
        debug {
            storeFile file('debug.keystore')
            storePassword 'android'
            keyAlias 'androiddebugkey'
            keyPassword 'android'
        }
    }
    buildTypes {
        debug {
            signingConfig signingConfigs.debug
        }
        release {
            // Caution! In production, you need to generate your own keystore file.
            signingConfig signingConfigs.debug
            minifyEnabled enableMinifyInReleaseBuilds
        }
    }
}
`

describe('release signing plugin', () => {
  it('signs release builds with the upload key and debug builds with the debug key', () => {
    const result = addReleaseSigning(generated)

    expect(result).toContain("storeFile file(wmSetting('WM_UPLOAD_STORE_FILE'))")
    expect(result).toMatch(/release \{\s*\/\/ Caution![^\n]*\n\s*signingConfig signingConfigs\.release/)
    expect(result).toMatch(/debug \{\s*signingConfig signingConfigs\.debug/)
    expect(result).not.toMatch(/release \{[^}]*signingConfig signingConfigs\.debug/)
  })

  it('stops a release build that has no upload key', () => {
    expect(addReleaseSigning(generated)).toContain("throw new GradleException('Release build needs the upload key")
  })

  it('changes nothing the second time', () => {
    const once = addReleaseSigning(generated)
    expect(addReleaseSigning(once)).toBe(once)
  })

  it('refuses a build file it does not recognise', () => {
    expect(() => addReleaseSigning('android { }')).toThrow('no longer has the expected signing blocks')
  })
})
