import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { ChatMessage, ChatService, StreamEvent } from './chat.service';

@Component({
  selector: 'app-root',
  template: `
    <main class="shell">
      <header class="top">
        <h1>Client Assistant</h1>
        <p>An AI assistant for relationship managers.</p>
      </header>

      <section class="log" #log>
        @for (message of messages(); track $index) {
          <article class="msg" [class.user]="message.role === 'user'">
            @if (message.content) {
              <p>{{ message.content }}</p>
            } @else if (busy() && $last) {
              <p class="typing">Thinking…</p>
            }
          </article>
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
  private readonly log = viewChild<ElementRef<HTMLElement>>('log');

  protected readonly messages = signal<ChatMessage[]>([]);
  protected readonly draft = signal('');
  protected readonly busy = signal(false);

  protected async send(): Promise<void> {
    const content = this.draft().trim();
    if (!content || this.busy()) {
      return;
    }

    // The API is stateless, so every request carries the whole conversation.
    const history: ChatMessage[] = [...this.messages().filter((m) => m.content), { role: 'user', content }];

    // Add the question plus an empty answer that fills up as text streams in.
    this.messages.update((list) => [...list, { role: 'user', content }, { role: 'assistant', content: '' }]);
    this.draft.set('');
    this.busy.set(true);
    this.scrollToBottom();

    try {
      await this.chat.stream(history, (event) => this.handle(event));
    } catch {
      this.updateLast((m) => ({ ...m, content: m.content || 'Could not reach the API. Is it running?' }));
    } finally {
      this.busy.set(false);
    }
  }

  private handle(event: StreamEvent): void {
    switch (event.type) {
      case 'text':
        this.updateLast((m) => ({ ...m, content: m.content + event.text }));
        break;
      case 'error':
        this.updateLast((m) => ({ ...m, content: m.content ? `${m.content}\n${event.text}` : event.text }));
        break;
    }
    this.scrollToBottom();
  }

  private updateLast(change: (message: ChatMessage) => ChatMessage): void {
    this.messages.update((list) => list.map((m, i) => (i === list.length - 1 ? change(m) : m)));
  }

  private scrollToBottom(): void {
    requestAnimationFrame(() => {
      const element = this.log()?.nativeElement;
      if (element) {
        element.scrollTop = element.scrollHeight;
      }
    });
  }
}
