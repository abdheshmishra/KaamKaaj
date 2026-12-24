// Release signing for the Android apps (step 11.6, D-129). The generated android/ folder is not in Git and is made
// again by `expo prebuild`, so the signing set-up is written into it here, every time.
//
// The upload key never goes into Git. A local release build reads where it is from environment variables (or the same
// names in ~/.gradle/gradle.properties):
//   WM_UPLOAD_STORE_FILE      full path of the .jks / .keystore file (kept outside the repository, backed up safely)
//   WM_UPLOAD_STORE_PASSWORD  its password
//   WM_UPLOAD_KEY_ALIAS       the key's alias
//   WM_UPLOAD_KEY_PASSWORD    the key's password
// Without them a release build stops with a clear message instead of quietly signing with the public debug key.
// Expo's cloud build (EAS) signs with its own stored key and does not use these settings.
const { withAppBuildGradle } = require('expo/config-plugins')

const marker = '// wm-release-signing'

const releaseConfig = `
        release { ${marker}
            def wmSetting = { String name -> System.getenv(name) ?: findProperty(name) }
            if (wmSetting('WM_UPLOAD_STORE_FILE')) {
                storeFile file(wmSetting('WM_UPLOAD_STORE_FILE'))
                storePassword wmSetting('WM_UPLOAD_STORE_PASSWORD')
                keyAlias wmSetting('WM_UPLOAD_KEY_ALIAS')
                keyPassword wmSetting('WM_UPLOAD_KEY_PASSWORD')
            }
        }`

const guard = `
${marker}: a release build without the upload key fails here (never signed with the debug key).
gradle.taskGraph.whenReady { graph ->
    def wantsRelease = graph.allTasks.any { it.project == project && it.name.toLowerCase().contains('release') && (it.name.startsWith('assemble') || it.name.startsWith('bundle') || it.name.startsWith('install')) }
    def storeFile = System.getenv('WM_UPLOAD_STORE_FILE') ?: findProperty('WM_UPLOAD_STORE_FILE')
    if (wantsRelease && !storeFile) {
        throw new GradleException('Release build needs the upload key: set WM_UPLOAD_STORE_FILE, WM_UPLOAD_STORE_PASSWORD, WM_UPLOAD_KEY_ALIAS and WM_UPLOAD_KEY_PASSWORD (see Documentation/07_Deployment/DEPLOYMENT_GUIDE.md).')
    }
}
`

function addReleaseSigning(gradle) {
  if (gradle.includes(marker)) {
    return gradle
  }

  const debugConfig = /(signingConfigs\s*\{\s*debug\s*\{[^}]*\})/
  const releaseUsesDebug = /(release\s*\{[^}]*?)signingConfig signingConfigs\.debug/
  if (!debugConfig.test(gradle) || !releaseUsesDebug.test(gradle)) {
    throw new Error('with-release-signing: android/app/build.gradle no longer has the expected signing blocks; update the plugin.')
  }

  return (
    gradle
      .replace(debugConfig, `$1${releaseConfig}`)
      .replace(releaseUsesDebug, '$1signingConfig signingConfigs.release')
      .trimEnd() + '\n' + guard
  )
}

module.exports = function withReleaseSigning(config) {
  return withAppBuildGradle(config, (modConfig) => {
    if (modConfig.modResults.language !== 'groovy') {
      throw new Error('with-release-signing: expected a Groovy build.gradle.')
    }
    modConfig.modResults.contents = addReleaseSigning(modConfig.modResults.contents)
    return modConfig
  })
}

module.exports.addReleaseSigning = addReleaseSigning
