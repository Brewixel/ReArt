import { makeAutoObservable, runInAction } from "mobx"
import { PostCreateDto, PostDetailsDto } from "../models/post";
import agent from "../api/agent";

export default class PostStore {
    postRegistry = new Map<string, PostDetailsDto>();
    selectedPost: PostDetailsDto | undefined = undefined;
    editMode = false;
    loading = false;
    loadingInitial = false;
    feedPostIds: string[] = [];
    feedLoaded = false;
    feedLoading = false;
    feedError = false;
    nextCursor: string | null = null;
    private feedVersion = 0;

    constructor() {
        makeAutoObservable(this);
    }

    get feedPosts() {
        return this.feedPostIds
            .map(id => this.postRegistry.get(id))
            .filter((post): post is PostDetailsDto => post !== undefined);
    }

    loadPosts = async () => {
        if (this.feedLoading || (this.feedLoaded && !this.nextCursor)) return;

        const version = this.feedVersion;
        this.feedLoading = true;
        this.feedError = false;
        try {
            const page = await agent.Posts.list(this.nextCursor);
            if (version !== this.feedVersion) return;

            runInAction(() => {
                page.items.forEach(this.setPost);
                this.feedPostIds = [...new Set([...this.feedPostIds, ...page.items.map(post => post.id)])];
                this.nextCursor = page.hasNextPage ? page.nextCursor : null;
                this.feedLoaded = true;
            });
        } catch (error) {
            console.error(error);
            if (version === this.feedVersion) {
                runInAction(() => { this.feedError = true; });
            }
        } finally {
            if (version === this.feedVersion) {
                runInAction(() => { this.feedLoading = false; });
            }
        }
    }

    private resetFeed = () => {
        this.feedVersion++;
        this.feedPostIds = [];
        this.feedLoaded = false;
        this.feedLoading = false;
        this.feedError = false;
        this.nextCursor = null;
    }

    loadPost = async (id: string) => {
        let post = this.getPost(id);
        if (post) {
            this.selectedPost = post;
            return post;
        }
        else {
            this.loadingInitial = true;

            try {
                post = await agent.Posts.details(id);
                runInAction(() => {
                    this.selectPost(post!);
                    this.loadingInitial = false;
                });
                return post;
            } catch (error) {
                console.error(error);
                runInAction(() => {
                    this.loadingInitial = false;
                });
            }
        }
    }

    private setPost = (post: PostDetailsDto) => {
        post.createdAt = new Date(post.createdAt);
        this.postRegistry.set(post.id, post);
    }

    private selectPost = (post: PostDetailsDto) => {
        post.createdAt = new Date(post.createdAt);
        this.postRegistry.set(post.id, post);
        this.selectedPost = post;
    }

    private getPost = (id: string) => {
        return this.postRegistry.get(id);
    }

    createPost = async (postInput: PostCreateDto) => {
        this.loading = true;
        try {
            const createdPost = await agent.Posts.create(postInput);
            runInAction(() => {
                this.selectPost(createdPost);
                this.resetFeed();
                this.editMode = false;
                this.loading = false;
            });
            return createdPost.id;
        } catch (error) {
            console.error(error);
            runInAction(() => {
                this.loading = false;
            });
        }
    }

    updatePost = async (postInput: PostCreateDto) => {
        this.loading = true;
        try {
            const updatedPost = await agent.Posts.update(postInput);
            runInAction(() => {
                this.selectPost(updatedPost);
                this.editMode = false;
                this.loading = false;
            });
            return updatedPost.id;
        } catch (error) {
            console.error(error);
            runInAction(() => {
                this.loading = false;
            });
        }
    }

    deletePost = async (id: string) => {
        this.loading = true;
        try {
            await agent.Posts.delete(id);
            runInAction(() => {
                this.postRegistry.delete(id);
                if (this.feedLoading) {
                    this.resetFeed();
                } else {
                    this.feedPostIds = this.feedPostIds.filter(postId => postId !== id);
                }
                this.loading = false;
            });
        } catch (error) {
            console.error(error);
            runInAction(() => {
                this.loading = false;
            });
        }
    }

    updatePostLikes = (postId: string, likesInfo: any) => {
        runInAction(() => {
            if (this.selectedPost && this.selectedPost.id === postId) {
                this.selectedPost.likesInfo = likesInfo;
            }

            const postInRegistry = this.postRegistry.get(postId);
            if (postInRegistry) {
                postInRegistry.likesInfo = likesInfo;
                this.postRegistry.set(postId, postInRegistry);
            }
        });
    }
}
