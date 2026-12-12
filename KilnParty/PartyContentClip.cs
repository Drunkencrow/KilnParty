using Kiln;

namespace KilnParty;

// Native child widgets clip their drawing and input. Custom art is only painted when
// its entire item fits in that child's viewport.
internal readonly record struct PartyContentClip(float Left, float Top, float Right, float Bottom)
{
    internal static PartyContentClip FromChild(UiCursor cursor)
    {
        float top = cursor.ScreenY + cursor.ScrollY;
        float verticalPadding = Math.Max(0, top - cursor.WindowY);
        float horizontalPadding = Math.Max(0, cursor.ScreenX - cursor.WindowX);
        return new(cursor.ScreenX, top,
            Math.Min(cursor.ScreenX + cursor.AvailWidth, cursor.WindowX + cursor.WindowWidth - horizontalPadding),
            cursor.WindowY + cursor.WindowHeight - verticalPadding);
    }

    internal bool Contains(float left, float top, float right, float bottom) =>
        left >= Left - .5f && top >= Top && right <= Right + .5f && bottom <= Bottom;
}
