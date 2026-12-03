import { useEffect, useRef } from "react";
import { Button, Grid } from "semantic-ui-react";
import PostList from "./PostList";
import { useStore } from "../../../app/stores/store";
import { observer } from "mobx-react-lite";
import LoadingComponent from "../../../app/layout/LoadingComponent";


export default observer (function PostDashboard() {
    const {postStore} = useStore();
    const {loadPosts, feedLoaded, feedLoading, feedError, nextCursor} = postStore;
    const loadMore = useRef<HTMLDivElement>(null);

    useEffect(() => {
        if (!postStore.feedLoaded && !postStore.feedError) void loadPosts();
    }, [loadPosts, postStore]);

    useEffect(() => {
        if (!nextCursor || feedError || feedLoading || !loadMore.current) return;

        const observer = new IntersectionObserver(([entry]) => {
            if (entry.isIntersecting) void loadPosts();
        }, { rootMargin: '0px 0px 300px 0px' });
        observer.observe(loadMore.current);
        return () => observer.disconnect();
    }, [nextCursor, feedError, feedLoading, loadPosts]);

    if (!feedLoaded && feedLoading) return <LoadingComponent content='Loading posts...' />

    return (
        <Grid>
            <Grid.Column width='16'>
                <PostList />
                {feedLoaded && feedLoading && <p role='status'>Loading more posts...</p>}
                {feedError && (
                    <div>
                        <p>Could not load posts.</p>
                        <Button onClick={loadPosts}>Retry</Button>
                    </div>
                )}
                <div ref={loadMore} style={{ height: 1 }} aria-hidden='true' />
            </Grid.Column>
            {/* <GridColumn width='3'>
                <PostFilters />
            </GridColumn> */}
        </Grid>
    )
})
