# Changelog

All notable changes to this package are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the version
numbers follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `RequirementSet.IsEmpty`, so "nothing authored here" has one definition that
  counts nested groups rather than being re-derived at each call site.
- `StoryTimeScale`, the single owner of `Time.timeScale`. A counted stop for
  pausing and hit stop, with a separate base speed for slow motion underneath.
- `StoryGraphTrigger.SetAimTarget`, so a first person raycast decides which
  interactable is current instead of proximity.
- `check_ownership.py`, a pre-compile check that fails when a second place
  writes the cursor, the clock or the movement lock directly.

### Fixed

- Character Database, Item Database and Localization Table assets could not be
  opened at all: each class lived in a file of a different name, and Unity binds
  a `.cs` file to the one class whose name matches it, so the inspector reported
  a compile error that did not exist. The files are renamed to match.
- Eleven components could not be added through the Add Component menu, for the
  same reason: they shared a file with other classes. Each now has its own file.
- A quest failure condition built only out of nested groups was skipped, so the
  quest could never fail and nothing said so. The guard counted top level rules
  and ignored groups.
- A requirement group with nothing in it read as "always true" in the inspector,
  which on a Fail When group suggested the quest fails the moment it starts. It
  is skipped rather than passed, and now says "no rules".
- The translation keys foldout was clipped in a narrow inspector, because a
  foldout label does not wrap.
- The cursor could be relocked while a menu still needed it. The pause manager
  and the Free Cursor node used to snapshot and restore `Cursor.lockState`
  themselves, which is stale as soon as anything else frees the cursor in
  between. Both now borrow through the counted API in `StoryUi`.
- A first person game returned from alt-tab with a visible cursor, because the
  platform frees a locked cursor on focus loss and nothing wrote it back.
- Pausing during slow motion resumed at full speed, and a cutscene cancelled
  while paused resumed the game underneath the pause menu.
- The interact prompt could appear on one NPC while the crosshair highlighted
  another, because prompts were decided by proximity and aim was decided by a
  raycast.
- `StoryGraphTrigger` kept a static list of triggers that was never cleared
  between play sessions, so with domain reload disabled it accumulated entries
  from previous runs.
- A pause manager destroyed while paused left the game paused and the cursor
  borrowed for the rest of the session.
- `Rigidbody.velocity` replaced with `linearVelocity` for Unity 6.
- The first person interactor looked up its crosshair once in `Awake`, which is
  before the HUD it belongs to exists in the recommended setup.

## [0.1.0]

First internal version. Flow graph, state machine and behaviour tree runners on
a shared blackboard, 110 nodes, quest system, dialogue and quest log UI, item
screen, save and checkpoints, `.story` importer, graph editors for all three
models, and 22 runtime tests.
