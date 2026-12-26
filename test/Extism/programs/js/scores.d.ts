declare module "main" {
  export function greet(): I32;
  export function add(): I32;
  export function fail(): I32;
  export function words(): I32;
}

declare module "extism:host" {
  interface user {
    player(name: I64): I64;
  }
}
