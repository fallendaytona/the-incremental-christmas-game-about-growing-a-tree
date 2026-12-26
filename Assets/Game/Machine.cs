using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The company pushing machine for balls that are taller than the player. It only changes the view, never the rules.</summary>
    public class Machine : MonoBehaviour
    {
        const float UnfoldAt = 1.7f, FoldBelow = 1.5f;

        Game game;
        Transform cab;
        bool open;

        /// <summary>0 on foot, 1 in the cab.</summary>
        public float Share { get; private set; }
        /// <summary>Where the driver's eyes are.</summary>
        public Vector3 Seat { get; private set; }

        public void Build()
        {
            var m = new MeshBuilder();
            m.Box(new Vector3(0, -0.75f, 0.75f), new Vector3(1.5f, 0.4f, 0.3f), Paint.Enamel(0xD9772B), 0.08f);
            foreach (int x in new[] { -1, 1 }) m.Box(new Vector3(x * 0.8f, 0, 0.6f), new Vector3(0.07f, 1.8f, 0.07f), Paint.Enamel(0x1E6B66), 0.02f);
            cab = Kit.Make("Cab", m.Build("Cab"), transform);
        }

        public void Bind(Game g) { game = g; open = false; Share = 0; }

        public void Tick(Frame f)
        {
            open = game.Pushing && f.Diameter > (open ? FoldBelow : UnfoldAt);
            Share = Mathf.MoveTowards(Share, open ? 1 : 0, f.Dt * 2);
            // Inside the ball's outline seen from above and over its top, so it cannot enter walls the ball does not touch.
            Quaternion turn = Quaternion.Euler(0, f.Yaw, 0);
            Seat = f.BallCentre - turn * Vector3.forward * f.Diameter * 0.45f + Vector3.up * (f.Diameter * 0.6f + 1.2f);
            cab.gameObject.SetActive(Share > 0.01f);
            cab.SetPositionAndRotation(Seat, turn);
        }
    }
}
