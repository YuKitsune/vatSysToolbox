# vatSys Plugin Host

A vatSys plugin that loads other plugins, and starts and stops them while vatSys runs.

See [Hosting](../../README.md#hosting) to make a plugin that the plugin host can load.

## Use

Open the vatSys **Tools** menu, and click **Plugin Manager**.

- Click **Add Plugin**, and select the plugin assembly (`.dll`). The plugin host loads the plugin, but it does not start it. The dependencies must be in the same directory as the plugin assembly.
- Click **Start** or **Stop** beside a plugin to start or stop it.
- Click a plugin to show its log on the right side.

The list shows the ID, the version, the file name, and the state of each plugin. The version is the text in `version.txt` beside the plugin assembly. If there is no `version.txt`, the version is the file version of the assembly.

## Load a new build

The plugin host does not lock the plugin files. To try a change:

1. Build the plugin.
2. Click **Add Plugin**, and select the new build. You can select the same file again.
3. Stop the old build, and start the new build.

You can load many builds of a plugin with the same ID (for example, to compare a change with the old build). Only one of them can run at a time. The **Start** button is disabled while another plugin with the same ID runs.
