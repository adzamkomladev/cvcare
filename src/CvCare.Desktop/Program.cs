using CvCare.Desktop;

WindowOptions window = new() { Title = "CvCare", Width = 1160, Height = 780, MinWidth = 420, MinHeight = 480 };
return DesktopHost.Run(Composition.CreateApp(), window);
