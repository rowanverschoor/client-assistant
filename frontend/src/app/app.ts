import { Component, inject, signal } from '@angular/core';
import { ChatMessage, ChatService } from './chat.service';

@Component({
  selector: 'app-root',
  template: `
    <main class="shell">
      <header class="top">
        <h1>Client Assistant</h1>
        <p>An AI assistant for relationship managers.</p>
      </header>

      <section class="log">
        @for (message of messages(); track $index) {
          <article class="msg" [class.user]="message.role === 'user'">
            <p>{{ message.content }}</p>
          </article>
        }
        @if (busy()) {
          <article class="msg"><p class="typing">Thinking…</p></article>
        }
      </section>

      <form class="composer" (submit)="$event.preventDefault(); send()">
        <input
          #input
          type="text"
          placeholder="Ask a question…"
          aria-label="Message"
          [value]="draft()"
          (input)="draft.set(input.value)"
          [disabled]="busy()"
        />
        <button type="submit" [disabled]="busy() || !draft().trim()">Send</button>
      </form>
    </main>
  `,
})
export class App {
  private readonly chat = inject(ChatService);

  protected readonly messages = signal<ChatMessage[]>([]);
  protected readonly draft = signal('');
  protected readonly busy = signal(false);

  protected async send(): Promise<void> {
    const content = this.draft().trim();
    if (!content || this.busy()) {
      return;
    }

    // The API is stateless, so every request carries the whole conversation.
    const history: ChatMessage[] = [...this.messages(), { role: 'user', content }];
    this.messages.set(history);
    this.draft.set('');
    this.busy.set(true);

    try {
      const reply = await this.chat.send(history);
      this.messages.update((list) => [...list, { role: 'assistant', content: reply }]);
    } catch {
      this.messages.update((list) => [
        ...list,
        { role: 'assistant', content: 'Could not reach the API. Is it running?' },
      ]);
    } finally {
      this.busy.set(false);
    }
  }
}
