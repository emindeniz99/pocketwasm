#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
namespace PocketWasm.Samples
{
    /// <summary>How something gets from one value to the next.</summary>
    public enum Way
    {
        /// <summary>Begins fast and ends softly.</summary>
        Smooth,

        /// <summary>The same speed all the time.</summary>
        Straight,

        /// <summary>A little too far, and back.</summary>
        Over,

        /// <summary>Falls, and jumps up again a few times.</summary>
        Bounce,
    }

    // A number on its way to another one. unity/stage.mjs puts this file into both samples, Script games and Windows.
    sealed class Tween
    {
        public float From,
            To,
            Length,
            Time;
        public Way Way;

        public bool IsDone
        {
            get { return Time >= Length; }
        }

        public float Step(float seconds)
        {
            Time += seconds;
            if (IsDone)
                return To;
            float t = Time / Length,
                left = 1 - t;
            if (Way == Way.Smooth)
                t = 1 - left * left * left;
            else if (Way == Way.Over)
                t = 1 - left * left * (2.7f * left - 1.7f);
            else if (Way == Way.Bounce)
                t = Bounce(t);
            return From + (To - From) * t;
        }

        static float Bounce(float t)
        {
            if (t < 0.3636f)
                return 7.5625f * t * t;
            float middle = t < 0.7273f ? 0.5455f
                : t < 0.9091f ? 0.8182f
                : 0.9545f,
                floor = t < 0.7273f ? 0.75f
                : t < 0.9091f ? 0.9375f
                : 0.9844f;
            t -= middle;
            return 7.5625f * t * t + floor;
        }

        public Tween Copy()
        {
            return (Tween)MemberwiseClone();
        }
    }
}
#endif
