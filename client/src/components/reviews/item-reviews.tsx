import { useQueryClient } from '@tanstack/react-query'
import { Loader2, LogIn, MessageSquareText, Pencil, Star, Trash2 } from 'lucide-react'
import { useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { toast } from 'sonner'
import { apiErrorMessage } from '@/api/error-message'
import type { ItemReviewsDto, ReviewDto } from '@/api/generated/model'
import {
  getGetApiItemsItemIdReviewsQueryKey,
  useDeleteApiReviewsId,
  useGetApiItemsItemIdReviews,
  usePutApiItemsItemIdReviewsMine,
} from '@/api/generated/reviews/reviews'
import { errorsShownInline } from '@/api/query-client'
import { useAuth } from '@/auth/auth-context'
import { authPath } from '@/auth/return-path'
import { pageRoles } from '@/auth/roles'
import { FormAlert } from '@/components/form-alert'
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/i18n/format'
import { initialsOf } from '@/lib/initials'
import { cn } from '@/lib/utils'
import { REVIEWS_ANCHOR } from '@/components/reviews/use-reviews-tab'

/** Same limit as SaveReviewRequestValidator.CommentMaxLength on the server. */
const COMMENT_MAX = 1000

/** Five stars, filled up to `rating` (halves round to the nearest whole star). */
export function Stars({ rating, className }: { rating: number; className?: string }) {
  const filled = Math.round(rating)
  return (
    <span className={cn('flex items-center gap-0.5', className)} aria-hidden>
      {[1, 2, 3, 4, 5].map((n) => (
        <Star
          key={n}
          className={cn(
            'size-4',
            n <= filled
              ? 'fill-amber-400 text-amber-400'
              : 'fill-transparent text-muted-foreground/40',
          )}
        />
      ))}
    </span>
  )
}

/** "★★★★☆ 4.3 · 12 reviews" under the item's title, linking down to the reviews. */
export function RatingSummaryLink({ itemId }: { itemId: number }) {
  const { t } = useTranslation()
  const reviews = useGetApiItemsItemIdReviews(itemId)
  const data = reviews.data
  if (!data || data.reviewCount === 0 || data.averageRating == null) return null

  return (
    <a
      href={`#${REVIEWS_ANCHOR}`}
      className="inline-flex items-center gap-2 rounded-sm text-sm text-muted-foreground outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
    >
      <Stars rating={data.averageRating} />
      <span className="font-semibold text-foreground tabular-nums">
        {data.averageRating.toFixed(1)}
      </span>
      <span>· {t('reviews.count', { count: data.reviewCount })}</span>
      <span className="sr-only">
        {t('reviews.outOf', { rating: data.averageRating.toFixed(1) })}
      </span>
    </a>
  )
}

/**
 * The Reviews tab: the average with a bar per star count, the list, and a form for a customer
 * who has returned the item. Anyone can read; only the author or staff can delete a review.
 */
export function ItemReviews({ itemId }: { itemId: number }) {
  const { t } = useTranslation()
  const reviews = useGetApiItemsItemIdReviews(itemId)

  if (reviews.isPending) {
    return (
      <div className="grid gap-6 lg:grid-cols-[280px_minmax(0,1fr)]">
        <Skeleton className="h-40 rounded-2xl" />
        <Skeleton className="h-40 rounded-2xl" />
      </div>
    )
  }
  if (reviews.isError) return <FormAlert>{t('reviews.loadError')}</FormAlert>

  const data = reviews.data
  // Without reviews there is nothing to sum up: just the empty note and, if allowed, the form.
  if (data.reviewCount === 0) {
    return (
      <div className="flex max-w-3xl flex-col gap-6">
        <ReviewList itemId={itemId} reviews={[]} />
        <WriteReview itemId={itemId} data={data} />
      </div>
    )
  }

  return (
    <div className="grid items-start gap-8 lg:grid-cols-[280px_minmax(0,1fr)]">
      <RatingBreakdown data={data} />
      <div className="flex flex-col gap-6">
        <WriteReview itemId={itemId} data={data} />
        <ReviewList itemId={itemId} reviews={data.reviews} />
      </div>
    </div>
  )
}

function RatingBreakdown({ data }: { data: ItemReviewsDto }) {
  const { t } = useTranslation()
  const max = Math.max(1, ...data.ratingCounts)

  return (
    <div className="rounded-2xl border bg-card p-5 text-card-foreground lg:sticky lg:top-28">
      {data.averageRating == null ? (
        <p className="text-muted-foreground">{t('reviews.none')}</p>
      ) : (
        <div className="flex items-end gap-3">
          <span className="text-5xl leading-none font-bold tabular-nums">
            {data.averageRating.toFixed(1)}
          </span>
          <div className="flex flex-col gap-1 pb-1">
            <Stars rating={data.averageRating} />
            <span className="text-sm text-muted-foreground">
              {t('reviews.count', { count: data.reviewCount })}
            </span>
          </div>
          <span className="sr-only">
            {t('reviews.outOf', { rating: data.averageRating.toFixed(1) })}
          </span>
        </div>
      )}
      <ul className="mt-5 flex flex-col gap-2">
        {[5, 4, 3, 2, 1].map((stars) => {
          const count = data.ratingCounts[stars - 1] ?? 0
          return (
            <li key={stars} className="flex items-center gap-3 text-sm">
              <span className="flex w-8 shrink-0 items-center gap-1 tabular-nums">
                {stars}
                <Star className="size-3.5 fill-amber-400 text-amber-400" aria-hidden />
              </span>
              <span className="h-2 flex-1 overflow-hidden rounded-full bg-muted" aria-hidden>
                <span
                  className="block h-full rounded-full bg-amber-400"
                  style={{ width: `${(count / max) * 100}%` }}
                />
              </span>
              <span className="w-6 shrink-0 text-right text-muted-foreground tabular-nums">
                {count}
              </span>
              <span className="sr-only">{t('reviews.stars', { count: stars })}</span>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

/** The form, a "log in" prompt for guests, or a note on who may review. */
function WriteReview({ itemId, data }: { itemId: number; data: ItemReviewsDto }) {
  const { t } = useTranslation()
  const { status, hasRole } = useAuth()
  const location = useLocation()
  const [editing, setEditing] = useState(false)

  if (status === 'guest') {
    return (
      <Button asChild variant="outline" className="self-start">
        <Link to={authPath(`${location.pathname}${location.search}#${REVIEWS_ANCHOR}`)}>
          <LogIn aria-hidden />
          {t('reviews.logIn')}
        </Link>
      </Button>
    )
  }
  // Staff don't rent; signed-in customers who haven't returned the item get a short note.
  if (status !== 'authenticated' || !hasRole(...pageRoles.rentals)) return null
  // The empty list already says who can review.
  if (!data.canReview) {
    return data.reviewCount === 0 ? null : (
      <p className="text-sm text-muted-foreground">{t('reviews.onlyRenters')}</p>
    )
  }

  if (data.myReview && !editing) {
    return (
      <Button variant="outline" className="self-start" onClick={() => setEditing(true)}>
        <Pencil aria-hidden />
        {t('reviews.edit')}
      </Button>
    )
  }

  return (
    <ReviewForm
      itemId={itemId}
      existing={data.myReview ?? undefined}
      onDone={() => setEditing(false)}
    />
  )
}

function ReviewForm({
  itemId,
  existing,
  onDone,
}: {
  itemId: number
  existing: ReviewDto | undefined
  onDone: () => void
}) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const commentId = useId()
  const [rating, setRating] = useState(existing?.rating ?? 0)
  const [hover, setHover] = useState(0)
  const [comment, setComment] = useState(existing?.comment ?? '')
  const [ratingError, setRatingError] = useState<string>()
  const save = usePutApiItemsItemIdReviewsMine({ mutation: { meta: errorsShownInline } })

  const tooLong = comment.length > COMMENT_MAX

  function submit(event: React.FormEvent) {
    event.preventDefault()
    if (rating < 1) {
      setRatingError(t('reviews.ratingRequired'))
      return
    }
    if (tooLong) return
    save.mutate(
      { itemId, data: { rating, comment: comment.trim() || null } },
      {
        onSuccess: () => {
          toast.success(existing ? t('reviews.updated') : t('reviews.saved'))
          void queryClient.invalidateQueries({
            queryKey: getGetApiItemsItemIdReviewsQueryKey(itemId),
          })
          onDone()
        },
      },
    )
  }

  const shown = hover || rating

  return (
    <form
      noValidate
      onSubmit={submit}
      className="flex flex-col gap-4 rounded-2xl border bg-card p-5 text-card-foreground"
    >
      <h3 className="text-lg font-semibold">{existing ? t('reviews.edit') : t('reviews.write')}</h3>
      {save.error && <FormAlert>{apiErrorMessage(save.error)}</FormAlert>}

      <fieldset className="flex flex-col gap-1.5">
        <legend className="mb-1.5 text-sm font-medium">{t('reviews.rating')}</legend>
        <div className="flex gap-1" onMouseLeave={() => setHover(0)}>
          {[1, 2, 3, 4, 5].map((n) => (
            <button
              key={n}
              type="button"
              aria-label={t('reviews.stars', { count: n })}
              aria-pressed={rating === n}
              onMouseEnter={() => setHover(n)}
              onClick={() => {
                setRating(n)
                setRatingError(undefined)
              }}
              className="rounded-md p-0.5 outline-none focus-visible:ring-3 focus-visible:ring-ring/50"
            >
              <Star
                className={cn(
                  'size-8 transition-colors',
                  n <= shown
                    ? 'fill-amber-400 text-amber-400'
                    : 'fill-transparent text-muted-foreground/40',
                )}
                aria-hidden
              />
            </button>
          ))}
        </div>
        {ratingError && <p className="text-sm text-destructive">{ratingError}</p>}
      </fieldset>

      <div className="flex flex-col gap-1.5">
        <label htmlFor={commentId} className="text-sm font-medium">
          {t('reviews.comment')}
        </label>
        <textarea
          id={commentId}
          rows={4}
          value={comment}
          onChange={(event) => setComment(event.target.value)}
          placeholder={t('reviews.commentPlaceholder')}
          aria-invalid={tooLong || undefined}
          className="w-full rounded-lg border border-input bg-transparent px-3 py-2 text-base outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive md:text-sm dark:bg-input/30"
        />
        <p
          className={cn(
            'text-right text-xs text-muted-foreground tabular-nums',
            tooLong && 'text-destructive',
          )}
        >
          {tooLong
            ? t('reviews.commentLong', { max: COMMENT_MAX })
            : t('reviews.commentCount', { count: comment.length, max: COMMENT_MAX })}
        </p>
      </div>

      <div className="flex justify-end gap-2">
        {existing && (
          <Button type="button" variant="ghost" onClick={onDone}>
            {t('reviews.cancel')}
          </Button>
        )}
        <Button type="submit" disabled={save.isPending}>
          {save.isPending && <Loader2 className="animate-spin" aria-hidden />}
          {existing ? t('reviews.update') : t('reviews.submit')}
        </Button>
      </div>
    </form>
  )
}

function ReviewList({ itemId, reviews }: { itemId: number; reviews: ReviewDto[] }) {
  const { t } = useTranslation()

  if (reviews.length === 0) {
    return (
      <div className="flex items-center gap-3 rounded-2xl border border-dashed p-6 text-muted-foreground">
        <MessageSquareText className="size-6 shrink-0" aria-hidden />
        <div>
          <p className="font-semibold text-foreground">{t('reviews.none')}</p>
          <p className="text-sm">{t('reviews.noneText')}</p>
        </div>
      </div>
    )
  }

  return (
    <ul className="flex flex-col divide-y rounded-2xl border bg-card text-card-foreground">
      {reviews.map((review) => (
        <ReviewRow key={review.id} itemId={itemId} review={review} />
      ))}
    </ul>
  )
}

function ReviewRow({ itemId, review }: { itemId: number; review: ReviewDto }) {
  const { t } = useTranslation()
  const { formatDate } = useFormat()
  const { hasRole } = useAuth()
  const canDelete = review.isMine || hasRole(...pageRoles.desk)

  return (
    <li className="flex gap-4 p-5">
      <span
        className={cn(
          'flex size-10 shrink-0 items-center justify-center rounded-full bg-muted text-sm font-semibold',
          review.isMine && 'bg-primary text-primary-foreground',
        )}
        aria-hidden
      >
        {initialsOf(review.authorName)}
      </span>
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
          <p className="font-semibold">
            {review.authorName}
            {review.isMine && (
              <span className="ml-2 text-xs font-normal text-muted-foreground">
                ({t('reviews.you')})
              </span>
            )}
          </p>
          <p className="text-xs text-muted-foreground">
            {formatDate(review.createdAt)}
            {review.updatedAt && ` · ${t('reviews.edited')}`}
          </p>
        </div>
        <div className="mt-1 flex items-center gap-2">
          <Stars rating={review.rating} />
          <span className="sr-only">{t('reviews.stars', { count: review.rating })}</span>
        </div>
        {review.comment && <p className="mt-2 text-pretty whitespace-pre-line">{review.comment}</p>}
      </div>
      {canDelete && <DeleteReview itemId={itemId} reviewId={review.id} />}
    </li>
  )
}

function DeleteReview({ itemId, reviewId }: { itemId: number; reviewId: number }) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const [open, setOpen] = useState(false)
  const remove = useDeleteApiReviewsId()

  return (
    <AlertDialog open={open} onOpenChange={setOpen}>
      <Button
        variant="ghost"
        size="icon"
        className="shrink-0 text-muted-foreground hover:text-destructive"
        aria-label={t('reviews.delete')}
        onClick={() => setOpen(true)}
      >
        <Trash2 aria-hidden />
      </Button>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{t('reviews.deleteTitle')}</AlertDialogTitle>
          <AlertDialogDescription>{t('reviews.deleteText')}</AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel>{t('reviews.cancel')}</AlertDialogCancel>
          <AlertDialogAction
            className="bg-destructive text-white hover:bg-destructive/90"
            disabled={remove.isPending}
            onClick={(event) => {
              event.preventDefault()
              remove.mutate(
                { id: reviewId },
                {
                  onSuccess: () => {
                    toast.success(t('reviews.deleted'))
                    setOpen(false)
                    void queryClient.invalidateQueries({
                      queryKey: getGetApiItemsItemIdReviewsQueryKey(itemId),
                    })
                  },
                },
              )
            }}
          >
            {remove.isPending && <Loader2 className="animate-spin" aria-hidden />}
            {t('reviews.delete')}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}
