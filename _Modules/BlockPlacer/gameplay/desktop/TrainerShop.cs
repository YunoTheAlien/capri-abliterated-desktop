using BlockPlacer.Gameplay;
using System.Windows.Controls;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static void PetRows(StackPanel panel,PetOffer[] pets,Action<PetOffer> buy){
        panel.Children.Add(SectionBand("TRAINED PETS",pets.Length.ToString()));
        if(pets.Length==0)panel.Children.Add(Compact("Needs a crystal and food",13,muted));
        foreach(var pet in pets){
            string role=pet.Guard?"Guard":"Companion";
            if(pet.Lessons<Animal.Trained){
                panel.Children.Add(Compact($"{pet.Name} · Lesson {pet.Lessons}/{Animal.Trained}",13,muted));
                continue;
            }
            var button=ConfirmAction($"{pet.Name} · {pet.Price} coins",$"Buy {role.ToLowerInvariant()}?",()=>buy(pet));
            VillageHelp(button,$"{role} · {pet.Health} health · {pet.Armour} armour");
            panel.Children.Add(button);
        }
    }
    static void ShowPets(PetOffer[] pets,Action back,Action<PetOffer> buy,Action<string,string,Response[]> show){
        var options=new List<Response>();
        foreach(var pet in pets){
            var role=pet.Guard?"Guard":"Companion";
            if(pet.Lessons<Animal.Trained){
                options.Add(new($"{pet.Name} · Training {pet.Lessons}/{Animal.Trained}",null,Item:pet.Crystal));
                continue;
            }
            options.Add(new($"{pet.Name} · {role} · {pet.Price} coins",()=>{
                var words=pet.Guard?"This one can protect a resident’s workplace.":"This little one is a companion.";
                show(words,$"{pet.Health} health · {pet.Armour} armour",
                    [new($"Pay {pet.Price} festival coins",()=>buy(pet),Item:pet.Crystal),new("Back",back)]);
            },Item:pet.Crystal));
        }
        options.Add(new("Back",back));
        show(pets.Length==0?"Bring a soul crystal to my chest.":
            "One meal per lesson. Crystal included.","Trainer farm",options.ToArray());
    }
}
