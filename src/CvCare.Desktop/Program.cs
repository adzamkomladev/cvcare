using CvCare.Desktop;
using CvCare.Desktop.Look;

WindowOptions window = new() { Title = Brand.Name, Width = 1160, Height = 780, MinWidth = 420, MinHeight = 480 };
DesktopOptions options = new() { Icon = Brand.Icon(), Fonts = Faces.Interface, AddFonts = Faces.Add };
return DesktopHost.Run(Composition.CreateApp(), window, options);
