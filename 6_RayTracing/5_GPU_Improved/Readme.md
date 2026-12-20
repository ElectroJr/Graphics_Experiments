This modifies the previous gpu-shader to better handle diffusive & specular rays.
In particular, it adds cosine-weighting for diffuse rays, and changes how the specular ray randomization works.

<img src="image.png" width="400">
