using CvCare.Desktop;
using CvCare.Desktop.Look;

DesktopOptions options = new() { Icon = Brand.Icon(), Fonts = Faces.Interface, AddFonts = Faces.Add };
return DesktopHost.Run(Composition.CreateApp(), CvCareApp.Opening, options);
