# 10. What a model may read for the user

**Decision.** A model can copy an advert out of screenshots, and sort a description of someone's work into a profile.
Neither can be allowed to put something untrue on a CV, and they are held back in different ways.

- **Screenshots are for adverts only.** Code can't tell whether a picture was read right. An advert is never evidence, so
  a misread word can cost relevance and not truth. The text lands in the advert field for the user to read over. A CV or
  a certificate isn't read from a picture, because what came out would count as a fact.
- **A description is only ever copied from.** A model points at the parts of the user's text, and code takes the words
  from there: no word a model wrote gets into the draft. A sentence is taken whole where a part of it would say more
  ("built the API" out of "I helped build the API"). What was never done, only wished for, or done by someone else is
  left out and counted. A title, a date or an
  achievement that stands by one employer can't go under another. Code reads the dates itself, and only when they are given to the month. The draft opens in the
  profile form, and only the user's Save makes it a fact.

An earlier version let the model reword and held the result against the sentence with `ClaimChecker`. That is right for
a CV, where the fact stays under the line. Here the wording becomes the fact, so what slips through can't be seen again.

**Cost.** The draft reads like the user's own notes, and tailoring does the polishing. The words that show doubt are a
list, fullest in English, so an unusual turn of phrase can get past it or cost a true line. A sentence that names no
employer can still be put under the wrong one, so the form asks for every entry to be read over. Someone with only a
paper CV has to type or scan it elsewhere.
