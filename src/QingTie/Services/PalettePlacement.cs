using QingTie.Models;

namespace QingTie.Services;

internal static class PalettePlacement
{
    private const int EdgeMargin = 8;
    private const int CursorOffsetX = -6;
    private const int CursorGapY = 18;
    private const int CursorGapX = 18;
    private const int CursorSideBiasY = -12;

    public static (int X, int Y) Calculate(
        string? popupPosition,
        int windowWidth,
        int windowHeight,
        NativeMethods.RECT workArea,
        int mouseX,
        int mouseY)
    {
        return popupPosition == PopupPositions.Center
            ? CalculateCenter(windowWidth, windowHeight, workArea)
            : CalculateBelowMouse(windowWidth, windowHeight, workArea, mouseX, mouseY);
    }

    /// <summary>
    /// Places the palette below the mouse cursor. If that would leave the
    /// monitor work area, tries above, then right, then left of the cursor,
    /// keeping the palette as close to the pointer as the screen allows.
    /// </summary>
    public static (int X, int Y) CalculateBelowMouse(
        int windowWidth,
        int windowHeight,
        NativeMethods.RECT workArea,
        int mouseX,
        int mouseY)
    {
        var minX = workArea.Left + EdgeMargin;
        var maxX = workArea.Right - EdgeMargin - windowWidth;
        var minY = workArea.Top + EdgeMargin;
        var maxY = workArea.Bottom - EdgeMargin - windowHeight;

        var anchoredX = Math.Clamp(mouseX + CursorOffsetX, minX, Math.Max(minX, maxX));

        // Preferred: immediately below the pointer.
        var belowY = mouseY + CursorGapY;
        if (belowY >= minY && belowY <= maxY && maxX >= minX)
        {
            return (anchoredX, belowY);
        }

        // Second choice: above the pointer.
        var aboveY = mouseY - windowHeight - CursorGapY + 6;
        if (aboveY >= minY && aboveY <= maxY && maxX >= minX)
        {
            return (anchoredX, aboveY);
        }

        var sideY = Math.Clamp(mouseY + CursorSideBiasY, minY, Math.Max(minY, maxY));

        // Third choice: to the right of the pointer.
        var rightX = mouseX + CursorGapX;
        if (rightX >= minX && rightX <= maxX && maxY >= minY)
        {
            return (rightX, sideY);
        }

        // Fourth choice: to the left of the pointer.
        var leftX = mouseX - windowWidth - CursorGapX;
        if (leftX >= minX && leftX <= maxX && maxY >= minY)
        {
            return (leftX, sideY);
        }

        // The palette is larger than the available work area: keep it as
        // visible as possible, anchored near the mouse.
        return (anchoredX, Math.Clamp(belowY, minY, Math.Max(minY, maxY)));
    }

    /// <summary>
    /// Centers the palette in the monitor work area so the whole quick-pick
    /// list is shown in the middle of the screen.
    /// </summary>
    public static (int X, int Y) CalculateCenter(
        int windowWidth,
        int windowHeight,
        NativeMethods.RECT workArea)
    {
        var workWidth = workArea.Right - workArea.Left;
        var workHeight = workArea.Bottom - workArea.Top;
        var x = workWidth >= windowWidth
            ? workArea.Left + (workWidth - windowWidth) / 2
            : workArea.Left;
        var y = workHeight >= windowHeight
            ? workArea.Top + (workHeight - windowHeight) / 2
            : workArea.Top;
        return (x, y);
    }
}
