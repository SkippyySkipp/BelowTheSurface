# Frequently asked questions

## My additional Editor instances aren't synchronized anymore, what can I do?

One potential cause of synchronization issues between the main Editor and additional Editor instances is corruption within the `Library/VP` folder, which stores their data. If you suspect this is the case, try the following steps to resolve it:

- Close any active additional Editor instances.
- Close the main Unity Editor.
- Delete the `Library/VP` folder in your Unity project.
- Restart the Unity Editor.

The Multiplayer Play Mode package will automatically recreate the `Library/VP` folder. The additional Editor instance data will then be regenerated either when you re-enable the additional Editor instances through the Multiplayer Play Mode Window, or when you launch a scenario containing additional Editor instances.

> [!TIP]
> In Unity 6.6 or later, the [Refresh Virtual Project Folder](#how-do-i-use-the-refresh-virtual-project-folder-option) option performs these steps for you, without closing the main Editor.

## How do I use the Refresh Virtual Project Folder option?

> [!NOTE]
> This functionality is available in Unity 6.6 or later.

The Refresh Virtual Project Folder option deletes and recreates the project's `Library/VP` folder, without manually deleting files or closing the main Editor. This is useful when troubleshooting synchronization issues or unexpected behavior with additional Editor instances.

Because this option removes the whole `Library/VP` folder, it also removes the `SystemData.json` file that stores each instance's configuration, such as its tags and role. Unity regenerates this data the next time you launch a scenario or activate an instance.

To use this option:

1. Stop all additional Editor instances. Unity disables this option while any additional Editor instance is active or launching. The main Editor doesn't count, so you don't need to close it.
2. Open the **Active Scenario** window (**Window** > **Play Mode** > **Active Scenario**).
3. Select the **More options (⋮)** menu in the **Active Scenario** window.
4. Select **Refresh Virtual Project Folder**.

The next time you launch a scenario, Unity will automatically regenerate the Editor instances.

## How can I identify the currently running player instance from the code?

### For the main Editor instance

To find out if the current player is the main Editor or not, you can use the [`IsMainEditor`](https://docs.unity3d.com/ScriptReference/Unity.Multiplayer.PlayMode.CurrentPlayer-IsMainEditor.html) property from the [`CurrentPlayer`](https://docs.unity3d.com/ScriptReference/Unity.Multiplayer.PlayMode.CurrentPlayer.html) class, in the `Unity.Multiplayer.PlayMode` namespace.

### For additional Editor instances

Several arguments are passed to an additional Editor instance when it's launched, including the `-name` argument. To find out which Editor instance is currently running, you can parse the launch arguments from the Editor instance. Look for the `-name` argument: the value is the instance's name, which is `Player 2`, `Player 3`, or `Player 4` by default.

> [!NOTE]
> Multiplayer Play Mode doesn't launch the main Editor, so the main Editor doesn't receive a `-name` argument. An absent `-name` argument rules out an additional Editor instance, but it doesn't identify the main Editor: a local instance receives this argument only if you add it to that instance's launch arguments. To detect the main Editor, use `CurrentPlayer.IsMainEditor` instead of parsing launch arguments.

The `-name` argument exists primarily so that IDEs and debuggers can tell Editor processes apart. Treat it as a debugging aid rather than a stable API, and prefer `CurrentPlayer` wherever it covers your use case.

### For local instances

Multiplayer Play Mode doesn't have a generic API that identifies which player is currently running. You can achieve parity with the main Editor instance by using the same `-name` argument as part of the advanced configuration for the local instance. It will be up to you to choose a name and parse it from the code.

### Sample code to parse the `-name` argument

One way to parse the `-name` argument is by using the `System.Environment.GetCommandLineArgs()` method to get the list of the launch arguments and then search through that list.

C# example:

```csharp
using System;
using UnityEngine;

public class Example : MonoBehaviour
{
    void Start()
    {
        var arguments = Environment.GetCommandLineArgs();
        var nameIndex = Array.IndexOf(arguments, "-name");
        if (nameIndex < 0 || nameIndex + 1 >= arguments.Length)
        {
            // No -name argument, so this isn't an additional Editor instance.
            // It might be the main Editor, or a local instance without a configured
            // name. Use CurrentPlayer.IsMainEditor to detect the main Editor.
            return;
        }

        var playerName = arguments[nameIndex + 1];
        if (playerName == "Player 2")
        {
            // Do something
        }
    }
}
```

## My code assumes the uniqueness of the Editor and adding additional players breaks it. How can I fix it?

The best way to fix this is to update your code to check if the current player is the main Editor or not. You can use the `CurrentPlayer.IsMainEditor` property to check if the current player is the main Editor.

## What's the best way to assign a multiplayer role such as client, server, or client and server (host) to an instance?

The best way to assign a multiplayer role is to use the [Multiplayer Roles](https://docs.unity3d.com/Packages/com.unity.dedicated-server@1.3/manual/multiplayer-roles.html) that the [Dedicated Server package](https://docs.unity3d.com/Packages/com.unity.dedicated-server@1.3/manual/index.html) adds to your project. The use of tags for this purpose isn't recommended, because tags don't scale to local instances: `CurrentPlayer.Tags` is always empty outside of the Editor.

## I have issues running a scenario on my Android device, what can I do?

Issues with Android platforms often happen when the generated APK doesn't match the platform CPU architecture, or if the scripting backend isn't supported by your Android platform.

### Example with Google Pixel phones

1. Go to **Project Settings** > **Player** > **Android** > **Configuration**.
2. Ensure the selected scripting backend is `IL2CPP` rather than `MONO`.
3. Ensure the target architecture is ARM64.

For other Android-based platforms, refer to the corresponding platform documentation to see what architecture and scripting backend options are recommended.

## What to do when I see the error `Build Profile is not supported on the current platform`?

An instance displays the `Build Profile is not supported on the current platform: <platform>` error when the selected Build Profile targets a platform that your development machine can't run. Except for Android, the Build Profile's target platform must match the platform that the Unity Editor is running on.

To fix this error, follow these steps:

1. Open the Build Profile window (**File** > **Build Profiles**).
2. In the **Platforms** list, select the platform that matches the platform that the Unity Editor is running on.

A related error, `Build Profile is not supported or installed for this type of instance`, means that the Build Profile's target platform isn't available in your Editor. Install the corresponding platform module through the Unity Hub, or select a Build Profile that this instance type supports.

## I'm using Netcode for Entities and my subscenes don't load correctly on Editor instances

When working with Netcode for Entities, you may encounter issues if you enter Play Mode, start hosting, and then launch additional Editor instances. The subscenes might fail to load properly on the newly launched instances.

To work around this issue, use one of the following approaches:

-  Launch Editor instances before entering Play Mode: Start all Editor instances first, then enter Play Mode and begin hosting on the main Editor.
- Use a Play Mode Scenario: Configure a scenario that launches all instances and enters Play Mode together. This ensures all instances are ready before hosting begins.