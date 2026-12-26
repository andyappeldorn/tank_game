using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Follows from behind and above. Near walls it moves in and tilts down to keep the tank visible, and it stays above hills.</summary>
public partial class ChaseCamera : Camera3D
{
    private const float SearchStep = 0.25f;
    private const int RefineSteps = 6; // halves the search step to about 4 mm

    [Export] public float Distance { get; set; } = 7f;
    [Export] public float MinDistance { get; set; } = 1.5f;
    [Export] public float Height { get; set; } = 4f;
    [Export] public float PitchDegrees { get; set; } = 18f;
    [Export] public float CloseTilt { get; set; } = 0.6f;
    [Export] public float HullHeight { get; set; } = 0.4f;
    [Export] public float MoveInSpeed { get; set; } = 40f;
    [Export] public float MoveOutSpeed { get; set; } = 6f;
    [Export(PropertyHint.Layers3DPhysics)] public uint BlockMask { get; set; } = 0b1; // walls

    /// <summary>The least height above the ground of a hill, in meters.</summary>
    [Export] public float GroundClearance { get; set; } = 1f;

    public Terrain Ground { get; set; } = Terrain.Flat;

    private float? _distance;

    /// <summary>What the ray queries leave out. Kept, because a query without its own list makes a new one each time and leaves it to the garbage collector.</summary>
    private readonly Godot.Collections.Array<Rid> _nothing = [];

    /// <summary>Places the camera behind a tank standing at a point, facing the given yaw in radians.</summary>
    public void Follow(Vector3 tank, float yaw, float delta)
    {
        Vector3 back = Vector3.Back.Rotated(Vector3.Up, yaw);
        float clear = ClearDistance(tank, back);
        float current = _distance ?? clear;
        float speed = clear < current ? MoveInSpeed : MoveOutSpeed;
        current = Mathf.MoveToward(current, clear, speed * delta);
        _distance = current;

        // Tilt by part of the extra angle down to the tank, so the way ahead stays in view too.
        float lift = LiftAt(tank, back, current);
        float extra = AngleDownToTank(current, lift) - AngleDownToTank(Distance, 0f);
        float pitch = Mathf.DegToRad(PitchDegrees) + extra * CloseTilt;

        GlobalPosition = tank + back * current + Vector3.Up * (Height + lift);
        GlobalRotation = new Vector3(-pitch, yaw, 0f);
    }

    /// <summary>The longest distance up to the normal one from which no wall or hill hides the hull.</summary>
    private float ClearDistance(Vector3 tank, Vector3 back)
    {
        if (SeesHull(tank, back, Distance))
        {
            return Distance;
        }

        float blocked = Distance;
        float clear = Distance - SearchStep;
        while (clear > MinDistance && !SeesHull(tank, back, clear))
        {
            blocked = clear;
            clear -= SearchStep;
        }

        // Close in on the exact edge, so the camera glides instead of moving a search step at a time.
        for (int i = 0; i < RefineSteps; i++)
        {
            float middle = (clear + blocked) / 2f;
            if (SeesHull(tank, back, middle))
            {
                clear = middle;
            }
            else
            {
                blocked = middle;
            }
        }

        return Mathf.Max(clear, MinDistance);
    }

    private bool SeesHull(Vector3 tank, Vector3 back, float distance)
    {
        Vector3 hull = tank + Vector3.Up * HullHeight;
        Vector3 eye = tank + back * distance + Vector3.Up * (Height + LiftAt(tank, back, distance));
        if (!Ground.IsFlat && Ground.StrikePoint(hull, eye) is not null)
        {
            return false;
        }

        using var query = PhysicsRayQueryParameters3D.Create(hull, eye, BlockMask, _nothing);
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0;
    }

    /// <summary>How far above its normal height the camera must be to stay clear of the ground. Zero on a map without hills.</summary>
    private float LiftAt(Vector3 tank, Vector3 back, float distance) => Ground.IsFlat
        ? 0f
        : Mathf.Max(Ground.HeightBelow(tank + back * distance) + GroundClearance - (tank.Y + Height), 0f);

    private float AngleDownToTank(float distance, float lift) => Mathf.Atan2(Height + lift - HullHeight, distance);
}
