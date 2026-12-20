This modifies the previous gpu-shader so that the rendered objects not constant but instead are retrieved from a buffer that the CPU can control.
This also adds DearImGui for some basic object manipulation.
The ImGui is revealed when locking the camera, which will make the game window release the mouse, but disable camera rotation.

<img src="image.png" width="400">

