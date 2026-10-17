using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    /// <summary>
    /// Plays data-driven dialogues line by line with optional choices. Dialogues requested while another is
    /// running are queued, so quest chains (complete → next quest intro) play in order. Subtitles are the
    /// primary channel; voice playback is a presentation layer reacting to LineShown.
    /// </summary>
    public class DialogueService
    {
        struct Pending { public DialogueDef Def; public Action OnEnd; }

        readonly Func<string, DialogueDef> _lookup;
        readonly Queue<Pending> _queue = new Queue<Pending>();
        Pending _current;
        int _line;

        public bool Active { get; private set; }
        public bool ShowingChoices { get; private set; }
        public DialogueDef Current => Active ? _current.Def : null;
        public DialogueLine CurrentLine => Active && _line < _current.Def.lines.Length ? _current.Def.lines[_line] : null;

        /// <summary>Replaces {player}, {dragon}, {element} etc.</summary>
        public Func<string, string> Format = s => s;
        /// <summary>Handles a choice action keyword (e.g. "complete_talk").</summary>
        public Action<string> ActionHandler;

        public event Action Started;
        public event Action<DialogueLine, string> LineShown;      // line, formatted text
        public event Action<DialogueChoice[]> ChoicesShown;
        public event Action Ended;

        public DialogueService(Func<string, DialogueDef> lookup) { _lookup = lookup; }

        public bool Play(string id, Action onEnd = null)
        {
            var def = _lookup(id);
            if (def == null || def.lines.Length == 0) { onEnd?.Invoke(); return false; }
            _queue.Enqueue(new Pending { Def = def, OnEnd = onEnd });
            if (!Active) StartNext();
            return true;
        }

        void StartNext()
        {
            if (_queue.Count == 0) return;
            _current = _queue.Dequeue();
            _line = 0;
            ShowingChoices = false;
            bool wasActive = Active;
            Active = true;
            if (!wasActive) Started?.Invoke();
            Show();
        }

        void Show()
        {
            var l = _current.Def.lines[_line];
            LineShown?.Invoke(l, Format(l.text));
        }

        /// <summary>Advance to the next line (no effect while choices are displayed).</summary>
        public void Advance()
        {
            if (!Active || ShowingChoices) return;
            if (_line < _current.Def.lines.Length - 1)
            {
                _line++;
                Show();
                return;
            }
            if (_current.Def.choices != null && _current.Def.choices.Length > 0)
            {
                ShowingChoices = true;
                ChoicesShown?.Invoke(_current.Def.choices);
                return;
            }
            Finish(null);
        }

        public void Choose(int index)
        {
            if (!Active || !ShowingChoices) return;
            var choices = _current.Def.choices;
            if (index < 0 || index >= choices.Length) return;
            var c = choices[index];
            ShowingChoices = false;
            if (!string.IsNullOrEmpty(c.action)) ActionHandler?.Invoke(c.action);
            Finish(string.IsNullOrEmpty(c.next) ? null : c.next);
        }

        void Finish(string followUp)
        {
            var done = _current;
            if (!string.IsNullOrEmpty(followUp))
            {
                var next = _lookup(followUp);
                if (next != null)
                {
                    // Continue seamlessly with the follow-up, keeping the original completion callback.
                    _current = new Pending { Def = next, OnEnd = done.OnEnd };
                    _line = 0;
                    Show();
                    return;
                }
            }
            done.OnEnd?.Invoke();
            if (_queue.Count > 0) { StartNext(); return; }
            Active = false;
            Ended?.Invoke();
        }

        /// <summary>Abort everything (e.g. returning to the title screen).</summary>
        public void Clear()
        {
            _queue.Clear();
            if (Active) { Active = false; ShowingChoices = false; Ended?.Invoke(); }
        }
    }
}
