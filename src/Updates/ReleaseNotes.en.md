## Git update check before opening projects

- Projects connected to a remote Git repository now fetch automatically before opening. Up-to-date projects open directly.
- Incoming commits on the current branch trigger a prompt to pull and open, or continue with the current files.
- Local changes, ongoing Git operations and diverged commit histories block the update action and display the reason.
- Connection failures and missing tracking branches clearly explain that the check could not be completed, with options to open the current files or cancel.
- The check also applies when opening the last solution and project components in the same repository.
