using Godot;

namespace TankGame;

/// <summary>Follows from behind and above. Near walls it moves in and tilts down to keep the tank visible.</summary>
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
        float extra = AngleDownToTank(current) - AngleDownToTank(Distance);
        float pitch = Mathf.DegToRad(PitchDegrees) + extra * CloseTilt;

        GlobalPosition = tank + back * current + Vector3.Up * Height;
        GlobalRotation = new Vector3(-pitch, yaw, 0f);
    }

    /// <summary>The longest distance up to the normal one from which no wall hides the hull.</summary>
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
        Vector3 eye = tank + back * distance + Vector3.Up * Height;
        using var query = PhysicsRayQueryParameters3D.Create(hull, eye, BlockMask, _nothing);
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0;
    }

    private float AngleDownToTank(float distance) => Mathf.Atan2(Height - HullHeight, distance);
}
