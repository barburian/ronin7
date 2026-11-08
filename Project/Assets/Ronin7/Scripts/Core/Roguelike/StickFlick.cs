namespace Ronin7.Core
{
    /// <summary>P10-02: edge-triggered stick flick on one axis. Fires once past <see cref="Press"/>, re-arms under <see cref="Release"/>.</summary>
    public struct StickFlick
    {
        public const float Press = 0.7f;
        public const float Release = 0.3f;

        private bool armed;
        private bool primed;

        /// <summary>Returns -1/+1 on the flick edge, else 0.</summary>
        public int Update(float x)
        {
            if (!primed) { primed = true; armed = true; }
            if (armed && x >= Press) { armed = false; return 1; }
            if (armed && x <= -Press) { armed = false; return -1; }
            if (!armed && x > -Release && x < Release) armed = true;
            return 0;
        }
    }
}
