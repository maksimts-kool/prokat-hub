import { useTranslation } from 'react-i18next'
import { useGetApiItemsItemIdReviews } from '@/api/generated/reviews/reviews'

/** The id of the item page's tabs; a link to `#reviews` opens the Reviews tab. */
export const REVIEWS_ANCHOR = 'reviews'

/** "Reviews (3)" for the item's tab; just "Reviews" until they load or when there are none. */
export function useReviewsTabLabel(itemId: number): string {
  const { t } = useTranslation()
  const count = useGetApiItemsItemIdReviews(itemId).data?.reviewCount ?? 0
  return count > 0 ? t('reviews.tab', { count }) : t('reviews.title')
}
