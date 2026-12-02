## Project scanning and opening improvements

- Generated JavaScript dependency caches and incomplete temporary caches are no longer listed as separate projects. Real subprojects, independent Git repositories and explicitly added projects remain available.
- Push status labels now use distinct colors: green for pushed commits, orange for pending pushes, blue for incoming updates, yellow for missing tracking targets and gray for projects without commits.
- Open project now opens folder-based projects such as Flutter and web applications with their complete structure in Visual Studio Code. The side panel, context menu and quick open use the same behavior; Visual Studio solutions and project files retain their Visual Studio opening workflow.
- The context menu now includes Open project file to open the project definition separately. Open folder continues to open File Explorer.
