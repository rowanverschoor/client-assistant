import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { ChatMessage, ChatService, StreamEvent } from './chat.service';

interface UiMessage {
  role: 'user' | 'assistant';
  content: string;
  tools: string[];
}

const TOOL_LABELS: Record<string, string> = {
  list_clients: 'Looking up clients',
  get_portfolio: 'Reading portfolio',
  get_stock_price: 'Checking price',
};

@Component({
  selector: 'app-root',
  template: `
    <main class="shell">
      <header class="top">
        <h1>Client Assistant</h1>
        <p>Ask about your clients, their portfolios and current prices. All data is fictional.</p>
      </header>

      <section class="log" #log>
        @if (messages().length === 0) {
          <div class="empty">
            <p>Try one of these:</p>
            @for (suggestion of suggestions; track suggestion) {
              <button type="button" class="chip" (click)="send(suggestion)">{{ suggestion }}</button>
            }
          </div>
        }

        @for (message of messages(); track $index) {
          <article class="msg" [class.user]="message.role === 'user'">
            @for (tool of message.tools; track $index) {
              <span class="tool">{{ toolLabel(tool) }}…</span>
            }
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
          placeholder="Ask about a client or a stock…"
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

  protected readonly messages = signal<UiMessage[]>([]);
  protected readonly draft = signal('');
  protected readonly busy = signal(false);

  protected readonly suggestions = [
    "Give me a summary of Anna de Vries' portfolio",
    'Which client has the biggest position in ASML?',
    'What is ADYEN trading at right now?',
  ];

  protected toolLabel(tool: string): string {
    return TOOL_LABELS[tool] ?? tool;
  }

  protected async send(text: string = this.draft()): Promise<void> {
    const content = text.trim();
    if (!content || this.busy()) {
      return;
    }

    // The API is stateless, so every request carries the whole conversation.
    const history: ChatMessage[] = [
      ...this.messages()
        .filter((m) => m.content)
        .map(({ role, content }) => ({ role, content })),
      { role: 'user', content },
    ];

    this.messages.update((list) => [
      ...list,
      { role: 'user', content, tools: [] },
      { role: 'assistant', content: '', tools: [] },
    ]);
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
      case 'tool':
        this.updateLast((m) => ({ ...m, tools: [...m.tools, event.tool] }));
        break;
      case 'error':
        this.updateLast((m) => ({ ...m, content: m.content ? `${m.content}\n${event.text}` : event.text }));
        break;
    }
    this.scrollToBottom();
  }

  private updateLast(change: (message: UiMessage) => UiMessage): void {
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
