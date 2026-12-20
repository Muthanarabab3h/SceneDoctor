# Scene Doctor

Open **Tools > Scene Doctor** and press **Scan**. All loaded scenes are checked. Scanning never changes a scene.

## Settings

- **Ground Threshold (m)**: how far an object may hover above or sink into the ground before it is reported.
- **Below World Y**: objects under this height are reported as lost.

## How the checks work

- **Floating**: nothing touches the object, and there is a surface under most of it. Objects attached to a wall or ceiling are accepted.
- **Buried**: a surface wider than the object crosses it everywhere, or covers it from above with no ground below.
- **Duplicate colliders**: two colliders on one object with the same type and values.
- **Overlapping colliders**: two colliders on one object share at least half of the smaller one. A solid collider together with a trigger is accepted.
- **Invisible wall**: a solid collider with no renderer on its object, parents or children, and no other renderer covering it.

Inactive objects are only checked for missing scripts, meshes and materials.

## Fixes

- **Remove** deletes missing scripts or the extra collider. Missing scripts on a prefab instance must be removed in the prefab.
- **Snap** moves the object vertically onto the ground.

Use **Edit > Undo** to revert any fix.

## Scan from code

```csharp
using MuthanaRebabah.SceneDoctor;

var issues = SceneScanner.ScanOpenScenes(new ScanSettings());
var report = MarkdownReport.Build(issues, System.DateTime.Now);
```
