// A world of Box3D for C#: numbers in, and the places of all bodies as an array of 8 floats each.
#include <box3d/box3d.h>
#include <stdlib.h>
#define Export(name) __attribute__((export_name(name)))

static b3WorldId world;
static b3BodyId* bodies;
static float* places;
static int count, room;

Export("start") void start(float x, float y, float z, int maySleep) {
  b3WorldDef def = b3DefaultWorldDef();
  def.gravity = (b3Vec3){x, y, z};
  def.enableSleep = maySleep;
  world = b3CreateWorld(&def);
}

// A box, by half of its size. What it gives is its number.
Export("box") int box(int moves, float x, float y, float z, float hx, float hy, float hz) {
  b3BodyDef def = b3DefaultBodyDef();
  def.type = moves ? b3_dynamicBody : b3_staticBody;
  def.position = (b3Pos){x, y, z};
  if (count == room) {
    room = room * 2 + 64;
    bodies = realloc(bodies, room * sizeof *bodies);
    places = realloc(places, room * 8 * sizeof(float));
  }
  bodies[count] = b3CreateBody(world, &def);
  b3BoxHull hull = b3MakeBoxHull(hx, hy, hz);
  b3ShapeDef shape = b3DefaultShapeDef();
  shape.density = 1;
  shape.baseMaterial.friction = 0.5f;
  b3CreateHullShape(bodies[count], &shape, &hull.base);
  return count++;
}

Export("step") float* step(float seconds, int parts) {
  b3World_Step(world, seconds, parts);
  for (int i = 0; i < count; i++) {
    b3Pos p = b3Body_GetPosition(bodies[i]);
    b3Quat q = b3Body_GetRotation(bodies[i]);
    float* to = places + i * 8;
    to[0] = p.x, to[1] = p.y, to[2] = p.z;
    to[4] = q.v.x, to[5] = q.v.y, to[6] = q.v.z, to[7] = q.s;
  }
  return places;
}
