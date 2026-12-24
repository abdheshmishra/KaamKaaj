# Legal texts (D-130, KI-013)

The owner's legal texts go in this folder. They are shipped with the server and shown on the websites' help pages
(`/help/terms`, `/help/privacy`, `/help/provider-agreement`) through `GET /api/v1/legal/{document}`. The phone apps
open those pages.

## File names

`{document}-{version}.{language}.md`

- `document`: `terms`, `privacy` or `provider-agreement`
- `version`: the version people accept, the same as the server setting (`Terms:TermsVersion`,
  `Terms:PrivacyVersion`, `Terms:ProviderAgreementVersion`), for example `2027.1`. Letters, digits, `.`, `-`, `_`.
- `language`: `en` (needed) or `ne` (optional; Nepali readers see English when it is missing)

Example: `terms-2027.1.en.md`, `terms-2027.1.ne.md`.

## Writing the text

Plain text in UTF-8. A line starting with `# ` is a heading, `## ` a smaller heading, lines starting with `- ` make a
list, and an empty line starts a new paragraph. Nothing else is formatted; HTML is shown as typed.

## Publishing a new version

1. Add the new files (keep the old ones: they are the record of what people accepted before).
2. Change the matching `Terms:*Version` setting to the new version and restart the server.
3. Everyone is asked to accept the new Terms and Privacy policy the next time they use the app; providers accept the
   new agreement with their next application.

Until a text is here the pages say it is being prepared, and the server logs a "Not ready for real users yet" warning
at start-up outside Development.
