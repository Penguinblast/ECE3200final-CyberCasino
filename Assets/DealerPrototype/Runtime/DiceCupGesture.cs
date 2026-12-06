using System;

namespace DealerPrototype
{
    public sealed class DiceCupGesture
    {
        float last, distance, leg;
        int direction, reversals;
        bool fired;
        public void Begin(float x)
        {
            last = x;
            distance = leg = 0;
            direction = reversals = 0;
            fired = false;
        }

        public bool Move(float x)
        {
            float dx = x - last;
            last = x;
            distance += Math.Abs(dx);
            if (Math.Abs(dx) > 3)
            {
                int sign = dx > 0 ? 1 : -1;
                if (direction != 0 && direction != sign && leg >= 16)
                {
                    reversals++;
                    leg = 0;
                }

                direction = sign;
                leg += Math.Abs(dx);
            }

            if (fired || reversals < 2 || distance <= 100)
                return false;
            fired = true;
            return true;
        }
    }
}
