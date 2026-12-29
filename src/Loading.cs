using System;
using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>Something in the game is not as this mod needs it.</summary>
    public sealed class IncompatibleException : Exception
    {
        /// <param name="reason">Brief, for the player.</param>
        /// <param name="problems">Everything that was found, for the log.</param>
        public IncompatibleException(string reason, IReadOnlyCollection<string> problems) : base(reason) { Problems = problems; }

        public IReadOnlyCollection<string> Problems { get; }
    }

    /// <summary>
    /// How far loading has come. It has two parts: patching at startup, and a look at the game's cosmetics once those exist.
    /// The first error in either ends it for good. Nothing may be drawn, changed or sent before <see cref="Done"/>.
    /// </summary>
    public sealed class Loading
    {
        private enum Stage { NotStarted, Patched, Checking, Done, Failed }

        private readonly Action<Exception> _failed;
        private Stage _stage;

        /// <param name="failed">Called once, on the first error. Has to undo the patches.</param>
        public Loading(Action<Exception> failed) { _failed = failed; }

        public bool Done => _stage == Stage.Done;

        public void Patch(Action patch)
        {
            if (_stage != Stage.NotStarted) return;
            try
            {
                patch();
                _stage = Stage.Patched;
            }
            catch (Exception e) { Fail(e); }
        }

        /// <summary>Whether the mod may do its work. Call before anything that a patch does.</summary>
        /// <param name="check">Returns false if it is too early to tell, and throws if something is wrong.</param>
        /// <param name="start">Called once, when loading is done.</param>
        public bool Finish(Func<bool> check, Action start)
        {
            if (_stage != Stage.Patched) return Done;
            _stage = Stage.Checking; // The check can end up in our patches again.
            try
            {
                if (!check())
                {
                    _stage = Stage.Patched;
                    return false;
                }
            }
            catch (Exception e)
            {
                Fail(e);
                return false;
            }
            _stage = Stage.Done;
            start();
            return true;
        }

        private void Fail(Exception e)
        {
            _stage = Stage.Failed;
            _failed(e);
        }
    }
}
