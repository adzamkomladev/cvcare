using CvCare.Desktop;

namespace CvCare.Tests.Desktop;

public sealed class WindowTests
{
    [Fact]
    public void The_app_opens_filling_the_screen_and_goes_back_to_a_size_that_fits_a_small_laptop()
    {
        WindowOptions window = CvCareApp.Opening;

        Assert.Equal(WindowState.Maximized, window.State);
        Assert.True(window.Resizable);
        // 1366 by 768, less the taskbar and the borders.
        Assert.InRange(window.Width, window.MinWidth, 1350);
        Assert.InRange(window.Height, window.MinHeight, 710);
    }
}
