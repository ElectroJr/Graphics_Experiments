## About
This is a collection of various C# graphics / rendering projects that were sitting on my computer that I created back when I was originally learning about OpenGL & raytracing.
I've since cleaned them up a bit and intend to add a few more projects where I play around with Vulkan and Direct3D.

<table>
  <tr>
    <td><img src="1_OpenTK/image.png" width="400"></td>
    <td><img src="2_Advanced_Lighting/image.png" width="400"></td>
  </tr>
  <tr>
    <td><img src="6_RayTracing/1_CPU_Bounce/image.png" width="400"></td>
    <td><img src="6_RayTracing/5_GPU_Improved/image.png" width="400"></td>
  </tr>
</table>

## Overview of projects:
0. OpenGL_GLFW: Simple triangle demo, using OpenGL and GLFW via OpenTK
1. OpenTK: Phong shading demo, using OpenTK's window management instead of GLFW
2. Advanced_Lighting: Improved lighting by adding materials with diffuse and normal maps.
3. SDL3_OpenTK: Variant of the prior project that uses SDL3 for windowing instead of either GLFW or OpenTK. It still uses OpenTK for OpenGL.
4. SDL3_SilkNet: Variant of the prior project that uses Silk.Net instead of OpenTK for OpenGL bindings. Still uses SDL3 for windowing.
5. SilkNet: Once again, a variant of the prior project that uses Silk.Net for both rendering and windowing (no more OpenTK or SDL3).
6. RayTracing: A folder containing several iterations of ray tracers, namely:
   0. CPU: Simple CPU sphere rendering ray-tracer using SDL3 & OpenGL via OpenTK
   1. CPU_Bounce: Add ray bounces
   2. CPU_Roughness: Randomize ray bounces, multiple rays per pixel
   3. CPU_Light: Add light sources
   4. GPU: Moves computation to the GPU via a vertex shader.
   5. GPU_Improved: Better handling of diffusive & specular rays.
   6. GPU_Objects: Spheres become CPU-controlled objects, adds Dear ImGui for object manipulation. 
   7. GPU_Compute: Moves computation from the vertex shader to a compute shader.
6. DirectX: A folder containing several projects where I learn to use DirectX (via TerraFX bindings). The goal is just to reproduce the OpenGL "Advanced_Lighting" demo.

## Attributions

The OpenGL projects are generally based around Joey de Vries' [OpenGL guide](https://learnopengl.com), and most of the
images/assets come from there (CC BY 4.0).

## TODO

- Finish DirectX Demos:
  - Phong Shading
  - Normal & Specular maps
- Create variants of the lighting demos that use:
  - Vulkan
  - WebGPU
- Raytracing:
  - Implement BVH for many spheres
  - Add models / non-sphere shapes
  - BVH for models/polygons
- Play around with BRUTAL, Stride3D and Godot
