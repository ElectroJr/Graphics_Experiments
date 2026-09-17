#version 430 core

struct Material {
    vec4 DiffuseColor_Smoothness;
    vec4 SpecularColor_Probability;
    vec4 Light;
};


struct Sphere {
    vec4 Position_Radius2;
    Material Material;
};

#define SKY_COLOR vec3(0)
#define RAYSHIFT 0.0001f
#define PI 3.14159265359
#define TWO_PI 6.28318530718
#define NUM_RAYS 300
const float FLT_MAXVAL = 1.0/0.0;
#define FLT_INSIDE -10
#define AccumulationRate 0.005f
#define MAX_BOUNCE 6

const Material _whiteTile = Material(vec4(vec3(1.0), .98), vec4(vec3(1.0), .5f), vec4(0));
const Material _blackTile = Material(vec4(vec3(0.5), .98), vec4(vec3(1.0), .5f), vec4(0));
const vec3 _floorPosition = vec3(0, -.6f, 0);

layout(std140, binding = 0) uniform SSBO
{
    Sphere Spheres[8];
};

layout (local_size_x = 32, local_size_y = 32, local_size_z = 1) in;
layout(rgba32f, binding = 0) uniform image2D Image;

uniform mat4 ProjViewInv;
uniform int NumSpheres;
uniform int NumPixels;
uniform int NumSamples;
uniform float Time;
uniform sampler2D texture;
uniform vec3 CameraPosition;
uniform bool Toggle;


uint hash3(uint x, uint y, uint z) {
    x += x >> 11;
    x ^= x << 7;
    x += y;
    x ^= x << 3;
    x += z ^ (x >> 14);
    x ^= x << 6;
    x += x >> 15;
    x ^= x << 5;
    x += x >> 12;
    x ^= x << 9;
    return x;
}

int RandCount = 0;
int RandCount2 = 0;
ivec2 px;

float random(vec3 f) {
    uint mantissaMask = 0x007FFFFFu;
    uint one = 0x3F800000u;
    uvec3 u = floatBitsToUint(f);
    uint h = hash3(u.x, u.y, u.z);
    float result = uintBitsToFloat((h & mantissaMask) | one) - 1.0;
    RandCount += int(result*123);
    RandCount2 += int(result*51231) + 1;
    return result;
}

vec3 RandomVec()
{
    float z = random(vec3(px + vec2(RandCount, RandCount2), Time)) * 2 - 1;
    float theta = random(vec3(px + vec2(RandCount, RandCount2), Time * 1.3)) * TWO_PI;
    float r = sqrt(1 -  z * z);
    return vec3(r * cos(theta), r * sin(theta), z);
}

vec3 randvec3(int s) {
    return vec3(
    random(vec3(px + ivec2(s), Time)),
    random(vec3(px + ivec2(s), Time * 1.3)),
    random(vec3(px + ivec2(s), Time * 0.43)));
}

float GetIntersectionDistance(vec3 origin, vec3 direction, vec3 spherePos, float radius2)
{
    origin -= spherePos;
    float o2 = dot(origin, origin);
    float od = dot(origin, direction);

    // Is our ray starting inside of the sphere?
    // TODO better handling of raycasts from inside sphere
    if (o2 < radius2 - 0.0001)
    return FLT_INSIDE;

    // Is the direction moving away from the sphere?
    if (od > 0)
    return -1;

    float closestDistance2 = o2 - od * od;
    if (closestDistance2 >= radius2)
    return -1;

    float delta = radius2 - closestDistance2;
    float distance = - od - sqrt(delta);
    return distance;
}

void HandleFloorPlane(vec3 origin, vec3 direction, inout float distance, inout Material mat, inout vec3 normal)
{
    float dist = (_floorPosition.y - origin.y) / direction.y;
    if (dist < 0)
    return;// Not moving towards floor plane

    if (dist > distance)
    return;// Already collided with something else closer than the floor.

    vec3 dest = origin + direction * dist;
    vec3 relDest = dest - _floorPosition;

    // Floor bounds
    if (abs(relDest.x) > 2 || abs(relDest.z) > 2)
    return;

    distance = dist;

    // Checkerboard pattern
    relDest = (relDest + vec3(2)) * 2;
    int x = int(relDest.x);
    int y = int(relDest.z);
    mat =  (((x ^ y) & 1) == 1) ? _whiteTile : _blackTile;
    normal = (direction.y < 0) ? vec3(0, 1, 0) : - vec3(0, -1, 0);
}

vec3 GetRayColor(vec3 origin, vec3 direction)
{
    vec3 accumulatedColor = vec3(0.0);
    vec3 mask = vec3(1.0);
    for (int nBounce = 0; nBounce < MAX_BOUNCE; nBounce++)
    {
        float distance = FLT_MAXVAL;
        vec3 normal;
        Material mat;
        for (int i = 0; i < NumSpheres; i++)
        {
            Sphere sphere = Spheres[i];
            float dist = GetIntersectionDistance(origin, direction, sphere.Position_Radius2.xyz, sphere.Position_Radius2.w);
            if (dist == -1)
            continue;

            if (dist >= distance)
            continue;

            distance = dist;
            vec3 hit = origin + direction * dist;
            normal = normalize(hit - sphere.Position_Radius2.xyz);
            mat = sphere.Material;

            if (distance == FLT_INSIDE)
            {
                // TODO better handling of ray starting inside sphere.
                // for now, just make it slightly darker.
                // TODO this currently makes a weird ring around the edge of spheres
                // I guess the bounce off the rim/edge of a sphere can bounce into the circle?
                return mat.DiffuseColor_Smoothness.xyz;
            }
        }

        HandleFloorPlane(origin, direction, distance, mat, normal);

        if (distance == FLT_MAXVAL)
        {
            accumulatedColor += mask * SKY_COLOR;
            break;
        }

        origin += direction * distance;

        float r = random(vec3(px + vec2(RandCount, RandCount2), Time * 0.123));
        bool isSpecular = r < mat.SpecularColor_Probability.w;

        vec3 vrand = RandomVec();
        vec3 specularDir = reflect(direction, normal);
        vec3 diffuseDir = normalize(normal + vrand);
        direction = normalize(mix(diffuseDir, specularDir, isSpecular ? mat.DiffuseColor_Smoothness.w : 0));

        accumulatedColor += mask * mat.Light.xyz;
        mask *= isSpecular ? mat.SpecularColor_Probability.xyz : mat.DiffuseColor_Smoothness.xyz;

        origin += direction * RAYSHIFT;
        if (dot(mask, mask) < 0.001)
        break;
    }

    return accumulatedColor;
}

void main()
{
    px = ivec2(gl_GlobalInvocationID.xy);
    float u = float(px.x)/(gl_NumWorkGroups.x * gl_WorkGroupSize.x);
    float v = float(px.y)/(gl_NumWorkGroups.y * gl_WorkGroupSize.y);
    vec2 ndc = vec2(u,v) * 2 - 1.0;
    vec4 world = ProjViewInv * vec4(ndc, -1.0, 1.0);
    vec3 WorldPos = world.xyz / world.w;
    vec3 direction = normalize(WorldPos - CameraPosition);

    // Attempt to keep framerate constant when resizing
    float ratio = float(NumPixels)/(800*800);
    int rays = int(float(NUM_RAYS)/ratio);

    vec3 color;
    for (int r = 0; r < rays; r++)
    {
        color += GetRayColor(WorldPos, direction);
    }
    color /= rays;

    float alpha = max(1.0 / (float(NumSamples) + 1.0), AccumulationRate);

    vec3 existing = imageLoad(Image, px).xyz;
    color = mix(existing, color, alpha);
    imageStore(Image, px, vec4(color,1));
}
