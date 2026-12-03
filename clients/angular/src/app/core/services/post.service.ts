import { Injectable } from '@angular/core';
import { BehaviorSubject, of, tap } from 'rxjs';
import { PostDetailsDto } from '../models/post.model';
import { ApiService } from '../http/api.service';

interface PostFeed {
  posts: PostDetailsDto[];
  nextCursor: string | null;
  loaded: boolean;
  loading: boolean;
  error: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class PostService {
  private readonly feed = new BehaviorSubject<PostFeed>({
    posts: [], nextCursor: null, loaded: false, loading: false, error: false
  });
  readonly feed$ = this.feed.asObservable();

  private readonly _selectedPost = new BehaviorSubject<PostDetailsDto | null>(null);
  readonly selectedPost$ = this._selectedPost.asObservable();

  private readonly _isLoading = new BehaviorSubject<boolean>(false);
  readonly isLoading$ = this._isLoading.asObservable();

  constructor(private apiService: ApiService) { }

  loadInitialPosts() {
    if (!this.feed.value.loaded && !this.feed.value.error) this.loadPosts();
  }

  loadPosts() {
    const previous = this.feed.value;
    if (previous.loading || (previous.loaded && !previous.nextCursor)) return;

    this.feed.next({ ...previous, loading: true, error: false });
    this.apiService.getPosts(previous.nextCursor).subscribe({
      next: page => {
        const posts = new Map(previous.posts.map(post => [post.id, post]));
        page.items.forEach(post => posts.set(post.id, post));
        this.feed.next({
          posts: [...posts.values()],
          nextCursor: page.hasNextPage ? page.nextCursor : null,
          loaded: true,
          loading: false,
          error: false
        });
      },
      error: () => this.feed.next({ ...previous, loading: false, error: true })
    });
  }

  loadPost(id: string) {
    this._isLoading.next(true);

    const cachedPost = this.feed.value.posts.find(p => p.id === id);
    if (cachedPost) {
      this._selectedPost.next(cachedPost);
      this._isLoading.next(false);
      return of(cachedPost);
    }

    return this.apiService.getPost(id).pipe(
      tap(post => {
        this._selectedPost.next(post);
        this._isLoading.next(false);
      })
    );
  }
}
