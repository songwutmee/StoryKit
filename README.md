# StoryKit

[![Status](https://img.shields.io/badge/status-work%20in%20progress-orange)](#status)
[![Version](https://img.shields.io/badge/version-0.1.0-blue)](package.json)
[![Unity](https://img.shields.io/badge/unity-6000.0%2B-black)](#requirements)
[![License](https://img.shields.io/badge/license-MIT-lightgrey)](LICENSE.md)

A visual scripting package for Unity, aimed at the parts of a game that are
about story: dialogue, quests, cutscenes, boss phases and enemy decisions.

This is a work in progress. I am building it as one solo project because those
four things usually end up split across Yarn Spinner, Ink, PlayMaker and Quest
Machine, and then none of them can see each other's data. Here they share one
blackboard, one event bus and one service layer, so a quest can check a variable
a dialogue set, and a boss state can play a cutscene graph and hand its moves to
a behaviour tree.

It is version 0.1. Read the Status section before you decide to use it for
anything real.

## What it can do today

Three runners, on the same foundation:

| Model | Used for | Runner |
|---|---|---|
| Flow graph | dialogue, quests, cutscenes | `FlowRunner` |
| State machine | boss phases, doors, traps, NPC routines | `StateMachineRunner` |
| Behaviour tree | enemy decision making | `BehaviorTreeRunner` |

Working right now:

- 110 nodes, grouped by what they are for: dialogue, camera, actors, quests,
  inventory, world state, player control, UI, audio, meta.
- Graph editors for all three models, with named output ports, live state
  highlighting during play, and a validation window.
- A quest system with nested conditions and requirement branching.
- Dialogue UI with a backlog, auto advance, skip, portraits and choices that
  work on a gamepad.
- A quest log, a survival horror style item screen, toasts and screen fades.
- Save and checkpoints, with a warning when a value cannot be serialised
  instead of silently dropping it.
- A `.story` text importer, so writers can work in a text file and the graph is
  compiled from it.
- A setup wizard that builds a working scene in one click.
- 22 runtime tests.

StoryKit is a director, not an actor. It decides what happens and when.
Movement, hitboxes and combat stay in your code, behind interfaces it calls.

## Before you install

Two things go in first. Neither is optional in the way it sounds.

**UniTask is required.** Nothing in this package compiles without it. Unity's
Package Manager cannot resolve a git dependency on behalf of another package, so
it will not pull UniTask in for you. Install it first, once per project, either
through the OpenUPM scoped registry in `Packages/manifest.json`:

```json
"scopedRegistries": [
  {
    "name": "package.openupm.com",
    "url": "https://package.openupm.com",
    "scopes": ["com.cysharp.unitask"]
  }
]
```

or straight from git, through *Package Manager > Add package from git URL*:

```
https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask
```

**Cinemachine 3.x is optional, but install it if you want the camera nodes to
do anything interesting.** Without it, the camera nodes still run and a built in
camera driver handles them, which is fine for a simple game and not much use for
a cutscene. Cinemachine is on Unity's own registry, so *Package Manager > Unity
Registry > Cinemachine* is all it takes. Version 3 only. The 2.x API is a
different set of type names and this package is written against 3.

**Input.** Either backend works, and the right one installs itself at runtime.
On Unity 6 the Input System package is already in a new project, so there is
nothing to do. On an older project that is still on the legacy Input Manager,
the legacy reader is used instead. If your project is set to "Input System
Package (New)" in *Player Settings > Active Input Handling* but the package
itself is not installed, add `com.unity.inputsystem` from the Unity Registry, or
input will silently do nothing at all.

## Install

Once UniTask is in:

```
https://github.com/songwutmee/storykit.git
```

Paste that into *Package Manager > Add package from git URL*.

## Quick start

*Tools > StoryKit > Setup* builds a scene that runs: a player, a camera, the
HUD, an NPC with a conversation, and the services wired together. Press play and
walk into the NPC. One menu click, and it is the fastest way to see the whole
loop.

There is a sample scene too. Package Manager only shows its Samples button for
packages installed from a registry, so for a git install, copy
`Samples_CopyToAssets/SmokeTest` out of the package folder into your `Assets`.

Everything the wizard does is available in code, so a graph can be built and
played without opening an editor window:

```csharp
var graph = ScriptableObject.CreateInstance<FlowGraphAsset>();

var start  = graph.AddNode(new StartNode());
var wait   = graph.AddNode(new WaitForEventNode { EventName = "Combat.BossDefeated" });
var reward = graph.AddNode(new GiveItemNode { ItemId = "sword_flame", Amount = 1 });
var save   = graph.AddNode(new AutoSaveNode());
var end    = graph.AddNode(new EndNode());

graph.SetEntry(start).Connect(start, wait);
graph.ConnectCompleted(wait, reward);
graph.Connect(reward, save).Connect(save, end);

await gameObject.AddComponent<FlowRunner>().PlayAsync(graph);
```

Your game only raises events:

```csharp
StoryEvents.Raise("Combat.BossDefeated");
```

## How it connects to your game

Three seams, and nothing else. StoryKit never holds a reference into game code.

- `StoryEvents` is a string keyed event bus. Fire and forget, no allocation per
  raise.
- `StoryServices` is an interface registry. A missing service warns once and
  returns null, so a graph authored before the system exists degrades instead of
  throwing.
- `Blackboard` is a key value store with a parent chain, global down to per
  instance, with write through.

Implement `IDialogueUI`, `ICameraService`, `IActorService` and the rest to use
your own systems, or start with the ones included and replace them later.

## Design decisions worth knowing

These are the constraints the package is built on. Most exist because the
obvious implementation turned out to be wrong in a way that only shows up in
play, not in code review.

**Cleanup is not optional.** `TaskNode.OnFinallyAsync` is abstract. You cannot
write a node that forgets to release what it took, because it will not compile.
Cancelling a task fires its completed output: cancel means "this phase is over",
not "something failed".

**Skipping a cutscene must not cost the player anything.** Every node declares
itself presentation or consequence. Fast forward races through presentation and
always runs consequence, so the game state after a skip matches having watched
the whole thing.

**Nothing is paired by list index.** Every choice, option and named output owns
the id of what it connects to. Reordering options in the inspector moves their
wires with them. An earlier version paired by drag order, which let a designer
swap two branches with no visible sign and no error. The game still ran. It just
told the wrong story.

**Shared global state has exactly one owner.** The cursor, the movement lock and
`Time.timeScale` are each written from one place, and borrowed everywhere else
through a count. Snapshot and restore is the tempting alternative and it falls
apart as soon as two features overlap: pause during slow motion, or a dialogue
closing inside a menu. There is a pre-compile check that fails if a second
writer appears.

**Statics are cleared before the scene loads.** Disabling domain reload makes
entering play mode instant, and leaves static fields holding the previous
session's values, so the first play works and the second is subtly broken.
Everything resets in `StoryKitLifecycle` on `SubsystemRegistration`.

**Input is asked, not read.** There is no `UnityEngine.Input` anywhere. A
project on the new input system would otherwise compile the whole package and
then silently do nothing.

## Status

Version 0.1, in development. Honestly:

- Compiles clean on Unity 6000.3.15f1, with the new Input System and
  Cinemachine 3.1.7, editor and runtime assemblies both.
- The 22 runtime tests exist and have not been run in the test runner yet.
- The full loop, meaning talk to an NPC, complete a quest, watch a cutscene,
  save and reload, has not been walked end to end. Expect rough edges.
- Saving supports one slot and has no UI.
- There is no main menu or settings screen yet, although `StoryPreferences`
  already holds the data one would show.
- `RandomBranchNode` still pairs its weights by the order the wires were
  dragged. Same class of problem as the choice bug above, lower stakes, on the
  list.

If you hit something, open an issue. I would rather hear about it.

## Requirements

- Unity 6000.0 or newer. Developed on 6000.3.15f1.
- UniTask. Required.
- Cinemachine 3.x. Optional, recommended.

## Repository layout

```
Runtime/     Foundation, Flow, Fsm, Bt, Quest, Save, Bridge, Defaults, Services
Editor/      Graph canvases, inspectors, setup wizard, validation, dashboard
Tests/       Runtime tests
Samples~/    Sample scene
```

## License

MIT. See [LICENSE.md](LICENSE.md).
