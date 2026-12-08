import { Injectable } from '@angular/core';

export interface ChatMessage {
  role: 'user' | 'assistant';
  content: string;
}

@Injectable({ providedIn: 'root' })
export class ChatService {
  private readonly url = '/api/chat';

  /** Sends the whole conversation and returns the assistant's answer. */
  async send(messages: ChatMessage[]): Promise<string> {
    const response = await fetch(this.url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ messages }),
    });

    if (!response.ok) {
      throw new Error(`Request failed with status ${response.status}`);
    }

    const body = (await response.json()) as { reply: string };
    return body.reply;
  }
}
