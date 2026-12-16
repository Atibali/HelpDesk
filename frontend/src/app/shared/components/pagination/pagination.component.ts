import { Component, computed, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-pagination',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './pagination.component.html',
  styleUrl: './pagination.component.scss'
})
export class PaginationComponent {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly itemLabel = input<string>('item(s)');
  readonly pageSizeOptions = input<number[]>([10, 20, 50]);
  readonly disabled = input<boolean>(false);
  readonly totalPagesInput = input<number | undefined>(undefined);
  readonly hasPreviousPage = input<boolean | undefined>(undefined);
  readonly hasNextPage = input<boolean | undefined>(undefined);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly totalPages = computed(() => {
    const provided = this.totalPagesInput();
    if (provided !== undefined) {
      return provided > 0 ? provided : 1;
    }
    const size = Math.max(1, this.pageSize());
    return Math.max(1, Math.ceil(this.totalCount() / size));
  });

  protected readonly rangeStart = computed(() => {
    if (this.totalCount() === 0) {
      return 0;
    }
    return (this.page() - 1) * this.pageSize() + 1;
  });

  protected readonly rangeEnd = computed(() => {
    if (this.totalCount() === 0) {
      return 0;
    }
    return Math.min(this.page() * this.pageSize(), this.totalCount());
  });

  protected readonly canGoPrevious = computed(() => {
    const provided = this.hasPreviousPage();
    return provided !== undefined ? provided : this.page() > 1;
  });

  protected readonly canGoNext = computed(() => {
    const provided = this.hasNextPage();
    return provided !== undefined ? provided : this.page() < this.totalPages();
  });

  protected goPrevious(): void {
    if (this.disabled() || !this.canGoPrevious()) {
      return;
    }
    this.pageChange.emit(this.page() - 1);
  }

  protected goNext(): void {
    if (this.disabled() || !this.canGoNext()) {
      return;
    }
    this.pageChange.emit(this.page() + 1);
  }

  protected onPageSizeSelect(nextSize: number): void {
    this.pageSizeChange.emit(Number(nextSize));
  }
}
