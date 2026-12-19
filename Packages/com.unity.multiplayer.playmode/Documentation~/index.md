# About Multiplayer Play Mode

Use Multiplayer Play Mode to test multiplayer functionality across multiple Players without leaving your development environment. This package enables quick creation of complex Play mode scenarios by simulating multiple Unity Editor instances and adding additional local instances simultaneously, accelerating iteration speed for faster development and testing of multiplayer features.

> [!NOTE]
> Starting with version 2.0, most Multiplayer Play Mode functionality is now part of the Unity engine through the Play Mode Framework and Multiplayer modules. This provides a more stable and integrated Play Mode experience. New functionalities will be added to the engine rather than the package, which is why specific engine versions are referenced throughout this documentation.

## Technical details

### Requirements

This version of Multiplayer Play Mode is compatible with the following Unity versions and platforms:

* Unity 6.3 LTS or later
* Windows, Mac platforms

### Limitations

Multiplayer Play Mode has some inherent technical limitations, specifically around scale and authoring.

#### Scale

Multiplayer Play Mode is designed for small-scale, local testing environments that can only support up to four total editor Players (the Editor Player and up to three additional Editor instances). Up to four locally built instances can also be added.

#### Authoring

The additional Editor instances created by Multiplayer Play Mode aren't fully featured Unity Editor instances. They're designed to be lightweight and optimized for testing multiplayer functionality. As such, they have some limitations compared to the main Editor Player:

- You can't create or change the properties of GameObjects in an additional Editor instance. Instead, use the main Editor Player to make changes and an Editor instance to test multiplayer functionality. Any changes you make in Play Mode in the main Editor Player reset when you exit Play mode.
- You can't access any main Editor Player functionality from an additional Editor instance.
- The Package Manager isn't available in additional Editor instances.
