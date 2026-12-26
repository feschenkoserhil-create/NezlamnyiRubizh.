# Free Android distribution on itch.io

The Android publishing step is optional and runs only when the Unity Android workflow is started manually with `publish_itch=true`.

## One-time account setup

1. Create a free creator account at https://itch.io and create a project page for **Незламний рубіж**.
2. In the repository settings, add the Actions repository variable `ITCHIO_GAME` with the lowercase target `username/game-slug` from that page.
3. In itch.io account settings, create/copy a Butler API key and add it to GitHub Actions secrets as `BUTLER_API_KEY`. Never commit this key or paste it into source files.
4. Run **Unity Android Build** with `publish_itch` enabled. The step uploads the verified APK to the `android` channel using Butler.

The workflow does not publish automatically on ordinary commits. It only uploads after a successful licensed Unity build and APK verification. A failed build cannot be published.

itch.io allows free project pages and free uploads; account-level file-size limits may apply. The game page should accurately describe the build and should not be marked as a finished full release until the Android build and online play have been tested.
