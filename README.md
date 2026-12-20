# Scene Doctor

A Unity Editor tool that scans your open scenes for common problems and helps you fix them before they reach a build.

![Scanning the demo scene, framing a floating object, snapping it to the ground and undoing the fix](docs/demo.gif)

![Scene Doctor window with the demo scene results](docs/window.png)

![Demo scene](docs/demo-scene.png)

## What it finds

| Issue | Severity | Fix button |
|---|---|---|
| Missing scripts | Error | Remove |
| Missing materials or broken shaders | Error | |
| Missing meshes | Error | |
| Objects floating above the ground | Warning | Snap |
| Objects buried in the ground | Warning | Snap |
| Duplicate colliders on one object | Warning | Remove |
| Colliders with no visible renderer nearby (invisible walls) | Warning | |
| Objects far below the world | Warning | |
| Overlapping colliders on one object | Info | |

- Click an issue to select the object and frame it in the Scene view.
- Every fix supports Undo.
- The ground threshold and the "below world" height are adjustable.
- Export the results as a Markdown report.

## Install

In Unity, open **Window > Package Manager**, choose **+ > Install package from git URL** and paste:

```
https://github.com/Muthanarabab3h/SceneDoctor.git?path=/Packages/com.muthanarebabah.scenedoctor
```

Built and tested with Unity 6000.3.1f1.

## Use

1. Open one or more scenes.
2. Open **Tools > Scene Doctor** and press **Scan**.
3. Click an issue to find it, or press its **Fix** button.

To try it quickly, import the **Demo Scene** sample from the Package Manager. It has one example of every issue and needs the Universal Render Pipeline.

## Limits

- The ground check uses 3D physics, so the ground needs a collider. 2D colliders are not checked.
- A prefab instance, or an object and its rendered parent, is checked as one piece.
- Results are hints. A floating platform may be exactly what you want.

## License

[MIT](LICENSE). Made by Muthana Rebabah.
