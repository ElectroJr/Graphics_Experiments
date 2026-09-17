This modifies the previous demo to use ONLY Silk.Net (i.e., no more SDL3 for windowing & inputs).

Though given that silk.net.windowing.sdl and silk.net.windowing.glfw nuget packages exist, I suspect that the built-in windowing may just be using sdl or glfw under the hood.

Turns out it defaults to GLFW