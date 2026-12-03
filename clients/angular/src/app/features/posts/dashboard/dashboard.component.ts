import { AfterViewInit, Component, DestroyRef, ElementRef, inject, OnInit, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { distinctUntilChanged, map } from 'rxjs';
import { PostService } from '../../../core/services/post.service';
import { PostListComponent } from '../post-list/post-list.component';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, PostListComponent],
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.css']
})
export class DashboardComponent implements OnInit, AfterViewInit {
  @ViewChild('loadMore', { static: true }) private loadMore!: ElementRef<HTMLDivElement>;
  private readonly postService = inject(PostService);
  private readonly destroyRef = inject(DestroyRef);
  readonly feed$ = this.postService.feed$;

  ngOnInit(): void {
    this.postService.loadInitialPosts();
  }

  ngAfterViewInit(): void {
    const target = this.loadMore.nativeElement;
    const observer = new IntersectionObserver(([entry]) => {
      if (entry.isIntersecting) this.loadPosts();
    }, { rootMargin: '0px 0px 300px 0px' });

    this.destroyRef.onDestroy(() => observer.disconnect());
    this.feed$.pipe(
      map(feed => feed.error || feed.loading ? null : feed.nextCursor),
      distinctUntilChanged(),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe(cursor => {
      observer.disconnect();
      if (cursor) observer.observe(target);
    });
  }

  loadPosts(): void {
    this.postService.loadPosts();
  }
}
