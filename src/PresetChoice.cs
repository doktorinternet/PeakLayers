namespace PeakLayers
{
    /// <summary>
    /// What a press in the favorites does. Wearing one and filling an empty spot take a single press. Anything that loses
    /// something takes two, on different buttons: replacing, deleting, and wearing one while the worn look is not saved.
    /// </summary>
    public sealed class PresetChoice
    {
        public enum Step { None, Replace, Delete, Confirm }

        public enum Result { Nothing, Save, Wear, Delete }

        public Step Current { get; private set; }

        /// <summary>The spot a result or <see cref="Step.Confirm"/> is about.</summary>
        public int Slot { get; private set; } = -1;

        public void Cancel() { Current = Step.None; }

        /// <param name="unsaved">Whether the worn look matches none of the presets.</param>
        public Result PressSlot(int slot, bool filled, bool unsaved)
        {
            Step step = Current;
            if (!filled && step == Step.Delete) return Result.Nothing; // Keep waiting for one to delete.
            Slot = slot;
            Current = Step.None;
            if (!filled || step == Step.Replace) return Result.Save;
            if (step == Step.Delete) return Result.Delete;
            if (!unsaved) return Result.Wear;
            Current = Step.Confirm;
            return Result.Nothing;
        }

        /// <summary>The left button: replace, cancel that, or go on after the warning.</summary>
        public Result PressLeft()
        {
            Step step = Current;
            Current = step == Step.None ? Step.Replace : Step.None;
            return step == Step.Confirm ? Result.Wear : Result.Nothing;
        }

        /// <summary>The right button: delete, or cancel.</summary>
        public void PressRight() { Current = Current == Step.None ? Step.Delete : Step.None; }
    }
}
