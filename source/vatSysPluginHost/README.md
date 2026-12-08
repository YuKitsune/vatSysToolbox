# vatSys Plugin Host

A vatSys plugin that loads other plugins, and starts and stops them while vatSys runs.

See [Hosting](../../README.md#hosting) to make a plugin that the plugin host can load.

## Use

Open the vatSys **Tools** menu, and click **Plugin Manager**.

- Click **Add Plugin**, and select the plugin assembly (`.dll`). The plugin host loads the plugin, but it does not enable it. The dependencies must be in the same directory as the plugin assembly.
- Click a plugin in the list to show its details, its controls, and its log on the right side.

The list shows the name, the version, and the state of each plugin. A filled dot shows that the plugin is enabled. A red dot shows that the last start failed. The version is the text in `version.txt` beside the plugin assembly. If there is no `version.txt`, the version is the file version of the assembly.

The controls of the selected plugin are:

- **Enable** or **Disable**: Starts or stops the plugin.
- **Reload**: Loads the plugin file again, and puts the new build in the place of the old build. If the old build is enabled, the plugin host disables it, and then enables the new build.
- **Unload**: Disables the plugin, and removes it from the list.

After **Reload** or **Unload**, the old build stays in memory until vatSys closes.

The log keeps the newest 1000 entries of each plugin. Select a level to show only the entries that have that level or a higher level. **Copy** copies the entries that show. **Clear** removes all the entries.

## Load a new build

The plugin host does not lock the plugin files. To try a change:

1. Build the plugin.
2. Select the plugin, and click **Reload**.

To compare a change with the old build, click **Add Plugin**, and select the new build. You can load many builds of a plugin with the same ID, but only one of them can be enabled at a time. The **Enable** button is disabled while another build of the plugin is enabled.
