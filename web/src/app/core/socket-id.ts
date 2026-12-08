import { Injectable, signal } from '@angular/core';

/** The current SignalR connection id, set by the realtime client once connected. */
@Injectable({ providedIn: 'root' })
export class SocketId {
  readonly value = signal<string | null>(null);
}
