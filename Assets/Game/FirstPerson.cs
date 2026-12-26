using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The player's eyes and gloves. It turns rule state into a camera pose; CameraRig applies it.</summary>
    public class FirstPerson : MonoBehaviour
    {
        const float EyeHeight = 1.65f;

        /// <summary>Settings.</summary>
        public float Sensitivity = 1, FieldOfView = 75;
        /// <summary>Head bob, shake and tilt. Off for players who get motion sick; gloves still move.</summary>
        public bool Motion = true;

        /// <summary>Result of the last Tick.</summary>
        public Vector3 Eye { get; private set; }
        public Quaternion Rotation { get; private set; }
        public float Fov { get; private set; }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        Game game;
        Machine machine;
        Transform hands, left, right;
        Vector2 stand;

        /// <summary>Things parented to the camera move with the view.</summary>
        public void Build(Transform camera)
        {
            hands = Kit.Group("Hands", camera);
            Mesh glove = new MeshBuilder().Ball(Vector3.zero, new Vector3(0.055f, 0.04f, 0.075f), Paint.Wool(0xB3262E), 3)
                .Cylinder(new Vector3(0, 0, -0.06f), 0.045f, 0.05f, 0.3f, Paint.Wool(0x2A3A63), 20, Quaternion.Euler(-90, 0, 0)).Build("Glove");
            left = Kit.Make("Left glove", glove, hands);
            right = Kit.Make("Right glove", glove, hands);
            machine = new GameObject("Pushing machine").AddComponent<Machine>();
            machine.Build();
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            stand = new Vector2(g.S.PlayerX, g.S.PlayerZ);
            Yaw = Mathf.Atan2(g.S.BallX - g.S.PlayerX, g.S.BallZ - g.S.PlayerZ) * Mathf.Rad2Deg;
            Pitch = 8;
            machine.Bind(g);
        }

        public void Look(Vector2 pixels)
        {
            Yaw = Mathf.Repeat(Yaw + pixels.x * 0.09f * Sensitivity, 360);
            Pitch = Mathf.Clamp(Pitch - pixels.y * 0.09f * Sensitivity, -85, 80);
        }

        /// <summary>For the development tools.</summary>
        public void Face(float yaw, float pitch) { Yaw = yaw; Pitch = pitch; }

        /// <summary>The player has just bought an upgrade.</summary>
        public void Bought(Upgrade u) { }

        public void Tick(Frame f)
        {
            // Taking hold moves the player around the ball at once; the view follows.
            stand = (stand - f.Player).sqrMagnitude > 100 ? f.Player : Vector2.Lerp(stand, f.Player, Kit.Damp(game.Pushing ? 12 : 30, f.Dt));
            Rotation = Quaternion.Euler(Pitch, Yaw, 0);
            machine.Tick(f);
            Vector3 onFoot = new Vector3(stand.x, EyeHeight, stand.y);
            Eye = Vector3.Lerp(onFoot, machine.Seat, machine.Share);
            Fov = FieldOfView;

            hands.gameObject.SetActive(f.Playing && machine.Share < 0.5f);
            float reach = game.Pushing ? 0.5f : 0.3f, y = game.Pushing ? -0.12f : -0.24f;
            Pose(left, -1); Pose(right, 1);

            void Pose(Transform t, int side)
            {
                t.localPosition = Vector3.Lerp(t.localPosition, new Vector3(side * 0.2f, y, reach), Kit.Damp(12, f.Dt));
                t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(game.Pushing ? -60 : -15, side * -8, 0), Kit.Damp(12, f.Dt));
            }
        }
    }
}
