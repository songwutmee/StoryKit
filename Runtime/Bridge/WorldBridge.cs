using UnityEngine;

namespace StoryKit.Bridge
{
    /// <summary>
    /// The world bridge: how graphs learn about the physical game.
    ///
    /// StoryKit never reads physics directly. Instead, small bridge components
    /// sit on GameObjects, watch the world (triggers, collisions, interactions)
    /// and translate what happens into StoryEvents / blackboard values.
    /// Graphs listen to those. This one-way street means:
    ///   - your player controller / jump / physics code stays 100% yours
    ///   - graphs stay engine-agnostic and testable
    ///   - designers wire "player entered the cave" without code
    /// </summary>

    /// <summary>
    /// Raises an event when something enters/exits this trigger volume.
    /// Works with both 3D and 2D physics. Put it on a GameObject with a
    /// Collider (isTrigger) or Collider2D (isTrigger).
    ///
    /// Example: box at cave entrance, eventName "Area.CaveEntered",
    /// filterTag "Player" → quest graph: WaitForEvent("Area.CaveEntered").
    /// </summary>
    [AddComponentMenu("StoryKit/Story Trigger Zone")]
    public sealed class StoryTriggerZone : MonoBehaviour
    {
        [Header("Event")]
        [SerializeField] private string _enterEventName = "Area.Entered";
        [SerializeField] private string _exitEventName;
        [Tooltip("Sent as the event payload. Defaults to this GameObject's name.")]
        [SerializeField] private string _payload;

        [Header("Filter")]
        [Tooltip("Only objects with this tag fire the event. Empty = anything.")]
        [SerializeField] private string _filterTag = "Player";

        [Header("Behaviour")]
        [Tooltip("Fire only once, then disable this component.")]
        [SerializeField] private bool _once;

        private string Payload => string.IsNullOrEmpty(_payload) ? gameObject.name : _payload;

        private bool Passes(GameObject other)
            => string.IsNullOrEmpty(_filterTag) || other.CompareTag(_filterTag);

        private void Fire(string eventName)
        {
            if (string.IsNullOrEmpty(eventName)) return;
            StoryEvents.Raise(eventName, Payload);
            if (_once) enabled = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (enabled && Passes(other.gameObject)) Fire(_enterEventName);
        }

        private void OnTriggerExit(Collider other)
        {
            if (enabled && Passes(other.gameObject)) Fire(_exitEventName);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (enabled && Passes(other.gameObject)) Fire(_enterEventName);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (enabled && Passes(other.gameObject)) Fire(_exitEventName);
        }
    }

    /// <summary>
    /// Raises an event on real (non-trigger) collision: projectile hits wall,
    /// crate lands on pressure plate, player collides with NPC.
    /// </summary>
    [AddComponentMenu("StoryKit/Story Collision Forwarder")]
    public sealed class StoryCollisionForwarder : MonoBehaviour
    {
        [SerializeField] private string _eventName = "World.Collision";
        [SerializeField] private string _filterTag = "";
        [SerializeField] private bool _once;

        private void Handle(GameObject other)
        {
            if (!enabled) return;
            if (!string.IsNullOrEmpty(_filterTag) && !other.CompareTag(_filterTag)) return;
            StoryEvents.Raise(_eventName, gameObject.name);
            if (_once) enabled = false;
        }

        private void OnCollisionEnter(Collision collision) => Handle(collision.gameObject);
        private void OnCollisionEnter2D(Collision2D collision) => Handle(collision.gameObject);
    }

    /// <summary>
    /// "Press E to talk" style interaction. Detects the player inside its
    /// trigger range and raises an event when Interact() fires.
    ///
    /// Input: if the legacy Input Manager is active it reads the key itself;
    /// with the new Input System, call Interact() from your input action instead
    /// (one line: reference this component in a PlayerInput UnityEvent).
    /// </summary>
    [AddComponentMenu("StoryKit/Story Interactable")]
    public sealed class StoryInteractable : MonoBehaviour
    {
        [SerializeField] private string _eventName = "Npc.Interact";
        [Tooltip("Payload identifying who was interacted with, e.g. npc id.")]
        [SerializeField] private string _payload;
        [SerializeField] private string _filterTag = "Player";


        [Tooltip("Optional highlight object shown while the player is in range.")]
        [SerializeField] private GameObject _prompt;

        public bool PlayerInRange { get; private set; }

        private void Awake()
        {
            if (_prompt != null) _prompt.SetActive(false);
        }

        /// <summary>Also callable from your own input code or a UI button.</summary>
        public void Interact()
        {
            if (!PlayerInRange || !enabled) return;
            if (StoryControl.MovementLocked) return;
            StoryEvents.Raise(_eventName,
                string.IsNullOrEmpty(_payload) ? gameObject.name : _payload);
        }

        private void Update()
        {
            // Nothing to interact with while a scene owns the player.
            if (PlayerInRange && !StoryControl.MovementLocked && StoryInput.Interact)
                Interact();
        }

        private void SetInRange(bool inRange)
        {
            PlayerInRange = inRange;
            if (_prompt != null) _prompt.SetActive(inRange);
        }

        private bool Passes(GameObject other)
            => string.IsNullOrEmpty(_filterTag) || other.CompareTag(_filterTag);

        private void OnTriggerEnter(Collider other) { if (Passes(other.gameObject)) SetInRange(true); }
        private void OnTriggerExit(Collider other) { if (Passes(other.gameObject)) SetInRange(false); }
        private void OnTriggerEnter2D(Collider2D other) { if (Passes(other.gameObject)) SetInRange(true); }
        private void OnTriggerExit2D(Collider2D other) { if (Passes(other.gameObject)) SetInRange(false); }
    }

    /// <summary>
    /// Mirrors a gameplay value into the blackboard every time it changes.
    /// Your health script calls Push(); FSM guards and BT conditions react.
    /// Example: boss health → key "hp" → auto phase transitions with zero coupling.
    /// </summary>
    [AddComponentMenu("StoryKit/Blackboard Value Pusher")]
    public sealed class BlackboardValuePusher : MonoBehaviour
    {
        [Tooltip("Blackboard key, e.g. 'hp' or 'player.stamina'.")]
        [SerializeField] private string _key = "hp";

        [Tooltip("Leave empty to write to the Global board. When set, writes to the "
               + "Instance board of a StateMachineRunner/BehaviorTreeRunner on this object.")]
        [SerializeField] private bool _useLocalRunnerBoard = true;

        private Blackboard ResolveBoard()
        {
            if (_useLocalRunnerBoard)
            {
                var fsm = GetComponent<Fsm.StateMachineRunner>();
                if (fsm != null && fsm.Board != null) return fsm.Board;
                var bt = GetComponent<Bt.BehaviorTreeRunner>();
                if (bt != null && bt.Board != null) return bt.Board;
            }
            return StoryState.Global;
        }

        /// <summary>Call from gameplay code: pusher.Push(currentHp / maxHp);</summary>
        public void Push(float value) => ResolveBoard().Set(_key, value, writeThrough: false);
        public void PushBool(bool value) => ResolveBoard().Set(_key, value ? 1f : 0f, writeThrough: false);
    }
}
