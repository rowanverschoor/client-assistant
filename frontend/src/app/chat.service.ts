import { Injectable } from '@angular/core';

export interface ChatMessage {
  role: 'user' | 'assistant';
  content: string;
}

/** Events the API streams back, one per "data:" line. */
export type StreamEvent =
  | { type: 'text'; text: string }
  | { type: 'tool'; tool: string }
  | { type: 'done' }
  | { type: 'error'; text: string };

@Injectable({ providedIn: 'root' })
export class ChatService {
  private readonly url = '/api/chat';

  /**
   * Sends the conversation and calls onEvent for every streamed event.
   * EventSource only supports GET, so this reads the Server-Sent Events
   * stream from a POST response with fetch instead.
   */
  async stream(messages: ChatMessage[], onEvent: (event: StreamEvent) => void): Promise<void> {
    const response = await fetch(this.url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ messages }),
    });

    if (!response.ok || !response.body) {
      throw new Error(`Request failed with status ${response.status}`);
    }

    const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
    let buffer = '';

    while (true) {
      const { value, done } = await reader.read();
      if (done) {
        break;
      }

      buffer += value;

      // Events are separated by a blank line.
      let end: number;
      while ((end = buffer.indexOf('\n\n')) !== -1) {
        const chunk = buffer.slice(0, end);
        buffer = buffer.slice(end + 2);

        for (const line of chunk.split('\n')) {
          if (line.startsWith('data:')) {
            onEvent(JSON.parse(line.slice('data:'.length).trim()) as StreamEvent);
          }
        }
      }
    }
  }
}
